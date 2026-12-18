'use strict';

const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const tcb = require('@cloudbase/node-sdk');

const GAME_KEY = (process.env.GAME_KEY || 'mohuo').trim();
const COLLECTION_NAME = `${GAME_KEY}_playerData`;
const HISTORY_COLLECTION = `${GAME_KEY}_playerData_history`;
const LIVEOPS_COLLECTION = `${GAME_KEY}_liveopsConfig`;
const SNAPSHOT_MIN_INTERVAL_MS = 10 * 60 * 1000;
const DEFAULT_LIVEOPS = (() => {
  try {
    return JSON.parse(fs.readFileSync(path.join(__dirname, 'liveops_default.json'), 'utf8'));
  } catch (_) {
    return { schemaVersion: 1, configVersion: 'fallback', timezone: 'Asia/Shanghai', killSwitch: true, events: [] };
  }
})();
let liveopsCache = { data: null, expMs: 0 };
const MAX_BYTES = Number(process.env.SAVE_MAX_BYTES) || 262144;
const PUBLISH_VERIFY_URL = (
  process.env.PUBLISH_VERIFY_URL ||
  'https://rosa-env-d7grf78r5dbd37323.service.tcloudbase.com/publish-auth/v1/auth/verify'
).trim();

const CORS_HEADERS = {
  'Access-Control-Allow-Origin': '*',
  'Access-Control-Allow-Methods': 'GET,POST,OPTIONS',
  'Access-Control-Allow-Headers': 'Content-Type,Authorization',
  'Access-Control-Max-Age': '86400',
};

let dbApp = null;
const verifyCache = new Map(); // sha256(token) -> { user, expMs }

function getDb() {
  if (!dbApp) {
    dbApp = tcb.init({ env: process.env.TCB_ENV || tcb.SYMBOL_CURRENT_ENV });
  }
  return dbApp.database();
}

function getCollection() {
  return getDb().collection(COLLECTION_NAME);
}

async function handleLiveOpsConfig() {
  const now = Date.now();
  if (liveopsCache.data && liveopsCache.expMs > now) {
    return { ...liveopsCache.data, serverUtcSec: Math.floor(now / 1000) };
  }
  let cfg = DEFAULT_LIVEOPS;
  let source = 'bundled_default';
  try {
    const res = await getDb().collection(LIVEOPS_COLLECTION).where({ key: 'active' }).limit(1).get();
    const doc = (res && Array.isArray(res.data) && res.data[0]) || null;
    if (doc && doc.config && typeof doc.config === 'object') {
      cfg = doc.config;
      source = 'cloudbase_db';
    }
  } catch (_) {
    // 集合尚未创建或只读异常时无缝降级至校验通过的内置默认配置，绝不阻塞客户端启动
  }
  const payload = { ...cfg, source };
  liveopsCache = { data: payload, expMs: now + 60000 }; // 60s 内存缓存兼顾 1 分钟内热更生效与低读耗时
  return { ...payload, serverUtcSec: Math.floor(now / 1000) };
}

function respond(statusCode, body) {
  return {
    statusCode,
    headers: { 'Content-Type': 'application/json; charset=utf-8', ...CORS_HEADERS },
    body: typeof body === 'string' ? body : JSON.stringify(body),
    isBase64Encoded: false,
  };
}

function httpError(status, code, message, data) {
  const err = new Error(message || code);
  err.status = status;
  err.code = code;
  if (data !== undefined) err.data = data;
  return err;
}

function normalizePath(path) {
  let p = String(path || '/');
  if (!p.startsWith('/')) p = `/${p}`;
  const prefix = `${GAME_KEY}-api`;
  const esc = prefix.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  p = p.replace(new RegExp(`^/(?:${esc})(?=/|$)`), '');
  if (!p) p = '/';
  if (p.length > 1 && p.endsWith('/')) p = p.slice(0, -1);
  return p;
}

function parseEvent(event) {
  event = event || {};
  const headers = {};
  for (const k of Object.keys(event.headers || {})) headers[k.toLowerCase()] = event.headers[k];
  if (event.httpMethod) {
    let raw = event.body || '';
    if (event.isBase64Encoded && raw) {
      try { raw = Buffer.from(raw, 'base64').toString('utf8'); } catch (_) {}
    }
    let body = {};
    if (raw) {
      try { body = JSON.parse(raw); } catch (_) { body = {}; }
    }
    return {
      method: String(event.httpMethod).toUpperCase(),
      path: normalizePath(event.path || '/'),
      body,
      headers,
    };
  }
  const action = String(event.action || '').replace(/^\/+/, '');
  return { method: 'POST', path: action ? `/${action}` : '/', body: event.body || {}, headers };
}

function verifyLocalHs256(token, secret) {
  const parts = token.split('.');
  if (parts.length !== 3) throw httpError(401, 'BAD_TOKEN', 'token 格式非法');
  const [hSeg, pSeg, sSeg] = parts;
  const expected = crypto.createHmac('sha256', secret).update(`${hSeg}.${pSeg}`).digest('base64')
    .replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  const a = Buffer.from(sSeg, 'utf8');
  const b = Buffer.from(expected, 'utf8');
  if (a.length !== b.length || !crypto.timingSafeEqual(a, b)) {
    throw httpError(401, 'BAD_TOKEN', 'token 签名无效');
  }
  const pad = (s) => s.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - (s.length % 4)) % 4);
  const payload = JSON.parse(Buffer.from(pad(pSeg), 'base64').toString('utf8'));
  const nowSec = Math.floor(Date.now() / 1000);
  if (typeof payload.exp === 'number' && payload.exp <= nowSec) {
    throw httpError(401, 'TOKEN_EXPIRED', 'token 已过期');
  }
  if (payload.game_key && payload.game_key !== GAME_KEY) {
    throw httpError(401, 'BAD_GAME_KEY', `game_key 不匹配: ${payload.game_key}`);
  }
  const userId = payload.sub || payload.user_id || '';
  if (!userId || !userId.includes(':')) throw httpError(401, 'BAD_TOKEN', 'token 缺少 userId');
  return { userId, platform: payload.platform || userId.split(':')[0] };
}

async function requireUser(req) {
  const authHeader = (req.headers && req.headers.authorization) || '';
  const m = /^Bearer\s+(.+)$/i.exec(authHeader);
  if (!m) throw httpError(401, 'NO_TOKEN', '缺少 Authorization: Bearer <token>');
  const token = m[1].trim();

  const localSecret = (process.env.PUBLISH_JWT_SECRET || process.env.MOHUO_JWT_SECRET || '').trim();
  if (localSecret) {
    return verifyLocalHs256(token, localSecret);
  }

  // 委托独立发行主路径 publish-auth/v1/auth/verify 校验，免重复维护密钥并内存短缓存 5 分钟
  const cacheKey = crypto.createHash('sha256').update(token).digest('hex');
  const cached = verifyCache.get(cacheKey);
  const now = Date.now();
  if (cached && cached.expMs > now) return cached.user;

  const res = await fetch(PUBLISH_VERIFY_URL, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: JSON.stringify({ token, game_key: GAME_KEY }),
  });
  let data = null;
  try { data = await res.json(); } catch (_) { data = null; }
  if (!res.ok || !data || !data.ok) {
    throw httpError(401, 'BAD_TOKEN', (data && data.error) || `publish-auth verify HTTP ${res.status}`);
  }
  const p = data.claims || data.payload || data;
  const gk = p.game_key || data.game_key || '';
  if (gk && gk !== GAME_KEY) {
    throw httpError(401, 'BAD_GAME_KEY', `game_key=${gk} 与 ${GAME_KEY} 不匹配`);
  }
  const userId = p.sub || p.user_id || data.user_id || '';
  if (!userId || !userId.includes(':')) {
    throw httpError(401, 'BAD_TOKEN', 'verify 未返回合法 user_id');
  }
  const user = { userId, platform: p.platform || data.platform || userId.split(':')[0] };
  const tokenExpMs = typeof p.exp === 'number' ? p.exp * 1000 : now + 300000;
  verifyCache.set(cacheKey, { user, expMs: Math.min(tokenExpMs, now + 300000) });
  if (verifyCache.size > 500) verifyCache.clear();
  return user;
}

function deriveRealPlayerAlias(userId) {
  const hash = crypto.createHash('sha256').update(`${GAME_KEY}:arena:${userId}`).digest('hex');
  const prefixes = ['青云侠', '墨渊客', '沧澜剑', '赤霄侠', '听风客', '孤鸿剑', '流云侠', '玄霄客'];
  const idx = parseInt(hash.slice(0, 2), 16) % prefixes.length;
  return `${prefixes[idx]}·${hash.slice(2, 6).toUpperCase()}`;
}

function extractArenaProfile(payload, userId, fallbackTs) {
  try {
    if (!payload || typeof payload.save !== 'string' || !payload.save) return null;
    const s = JSON.parse(payload.save);
    if (!s || typeof s !== 'object') return null;
    const power = Math.max(0, Math.floor(Number(s.HighestPower || 0)));
    if (power <= 0) return null;
    const realmLevel = Math.max(0, Math.min(35, Math.floor(Number(s.RealmLevel || 0))));
    const stage = Math.max(1, Math.floor(Number(s.HighestStageCleared || s.StageIndex || 1)));
    const specIndex = Math.max(0, Math.min(2, Math.floor(Number(s.ActiveSpecIndex || 0))));
    const score = Math.max(1000, Math.floor(Number(s.ArenaScore || 1000)));
    const rank = Math.max(1, Math.floor(Number(s.ArenaRank || 120)));
    const demonDamage = Math.max(0, Math.floor(Number(s.GuildBossBestDamage || 0)));
    const mirrorId = crypto.createHash('sha256').update(`${GAME_KEY}:mirror:${userId}`).digest('hex').slice(0, 10);
    return {
      mirrorId,
      name: deriveRealPlayerAlias(userId),
      realmLevel,
      stage,
      specIndex,
      power,
      score,
      rank,
      demonDamage,
      updatedAt: Number(fallbackTs || Date.now()),
    };
  } catch (_) {
    return null;
  }
}

async function handleArenaRivals(req) {
  const { userId } = await requireUser(req);
  const body = req.body || {};
  const myPower = Math.max(1200, Math.floor(Number(body.power || 1200)));
  const myRank = Math.max(4, Math.floor(Number(body.rank || 120)));

  const col = getCollection();
  const res = await col
    .where({ wiped: false })
    .orderBy('lastWriteAt', 'desc')
    .limit(40)
    .get();
  const docs = (res && Array.isArray(res.data)) ? res.data : [];

  const pool = [];
  const seenMirrorIds = new Set();
  for (const doc of docs) {
    if (!doc || !doc.userId || doc.userId === userId) continue;
    const prof = (doc.arenaProfile && doc.arenaProfile.power > 0)
      ? doc.arenaProfile
      : extractArenaProfile(doc.payload, doc.userId, doc.lastWriteAt || doc.updatedAt);
    if (!prof || prof.power <= 0 || seenMirrorIds.has(prof.mirrorId)) continue;
    seenMirrorIds.add(prof.mirrorId);
    pool.push(prof);
  }

  // 按目标战力梯队 [0.82x, 1.02x, 1.24x] 就近择优匹配最多 3 位真实云端玩家异步镜像，零造假不凑数！
  const targets = [Math.round(myPower * 0.82), Math.round(myPower * 1.02), Math.round(myPower * 1.24)];
  const chosen = [];
  const usedIds = new Set();
  for (const target of targets) {
    let best = null;
    let bestScore = Infinity;
    for (const c of pool) {
      if (usedIds.has(c.mirrorId)) continue;
      const ratioDiff = Math.abs(Math.log(Math.max(1, c.power) / Math.max(1, target)));
      if (ratioDiff < bestScore) {
        bestScore = ratioDiff;
        best = c;
      }
    }
    if (best) {
      usedIds.add(best.mirrorId);
      chosen.push(best);
    }
  }
  chosen.sort((a, b) => a.power - b.power);

  const rankSteps = [4, 11, 22];
  const rivals = chosen.map((c, idx) => ({
    mirrorId: c.mirrorId,
    name: c.name,
    realmLevel: c.realmLevel,
    stage: c.stage,
    specIndex: c.specIndex,
    power: c.power,
    score: c.score,
    rank: Math.max(1, Math.min(c.rank, myRank - (rankSteps[idx] || 4))),
    isRealPlayer: true,
  }));

  return {
    rivals,
    realCount: rivals.length,
    poolSize: pool.length,
    serverTs: Date.now(),
  };
}

function isWeekendCupUtc8(nowMs) {
  const utc8 = new Date(nowMs + 8 * 3600 * 1000);
  const dow = utc8.getUTCDay(); // 0=Sun, 6=Sat
  return dow === 0 || dow === 6;
}

async function handleLeaderboard(req) {
  const body = req.body || {};
  const rawBoard = String(body.board || 'power').toLowerCase().trim();
  const board = (rawBoard === 'stage' || rawBoard === 'demon') ? rawBoard : 'power';
  const limit = Math.max(1, Math.min(30, Math.floor(Number(body.limit || 30))));

  let callerUserId = '';
  try {
    if (req.headers && req.headers.authorization) {
      const u = await requireUser(req);
      callerUserId = (u && u.userId) || '';
    }
  } catch (_) {
    // 排行榜允许免鉴权公开浏览，携带有效 Bearer 时自动标记 isSelf 与 myRank
  }

  const col = getCollection();
  const res = await col
    .where({ wiped: false })
    .orderBy('arenaPower', 'desc')
    .limit(100)
    .get();
  const docs = (res && Array.isArray(res.data)) ? res.data : [];

  const list = [];
  const seen = new Set();
  for (const doc of docs) {
    if (!doc || !doc.userId || seen.has(doc.userId)) continue;
    const baseProf = (doc.arenaProfile && doc.arenaProfile.power > 0)
      ? doc.arenaProfile
      : extractArenaProfile(doc.payload, doc.userId, doc.lastWriteAt || doc.updatedAt);
    if (!baseProf || baseProf.power <= 0) continue;
    let demonDamage = Math.max(0, Math.floor(Number(baseProf.demonDamage || 0)));
    if (demonDamage <= 0 && doc.payload && typeof doc.payload.save === 'string') {
      try {
        const s = JSON.parse(doc.payload.save);
        demonDamage = Math.max(0, Math.floor(Number((s && s.GuildBossBestDamage) || 0)));
      } catch (_) {}
    }
    seen.add(doc.userId);
    list.push({
      mirrorId: baseProf.mirrorId,
      name: baseProf.name,
      realmLevel: baseProf.realmLevel,
      stage: baseProf.stage,
      specIndex: baseProf.specIndex,
      power: baseProf.power,
      demonDamage,
      isRealPlayer: true,
      isSelf: Boolean(callerUserId && doc.userId === callerUserId),
    });
  }

  list.sort((a, b) => {
    if (board === 'stage') return (b.stage - a.stage) || (b.power - a.power);
    if (board === 'demon') return (b.demonDamage - a.demonDamage) || (b.power - a.power);
    return (b.power - a.power) || (b.stage - a.stage);
  });

  let myRank = 0;
  for (let i = 0; i < list.length; i++) {
    list[i].rank = i + 1;
    if (list[i].isSelf) myRank = i + 1;
  }

  const nowMs = Date.now();
  const entries = list.slice(0, limit);
  return {
    board,
    entries,
    myRank,
    realCount: entries.length,
    totalRealPlayers: list.length,
    isWeekendCup: isWeekendCupUtc8(nowMs),
    serverTs: nowMs,
  };
}

function extractProgressMetrics(payload) {
  try {
    if (!payload || typeof payload.save !== 'string' || !payload.save) return null;
    const s = JSON.parse(payload.save);
    if (!s || typeof s !== 'object') return null;
    return {
      stage: Math.max(0, Math.floor(Number(s.HighestStageCleared || 0))),
      realm: Math.max(0, Math.floor(Number(s.RealmLevel || 0))),
      quest: Math.max(0, Math.floor(Number(s.CurrentQuestIndex || 0))),
      forge: Math.max(1, Math.floor(Number(s.ForgeLevel || 1))),
      kills: Math.max(0, Math.floor(Number(s.TotalKills || 0))),
      power: Math.max(0, Math.floor(Number(s.HighestPower || 0))),
    };
  } catch (_) {
    return null;
  }
}

function detectProgressRegression(existingPayload, incomingPayload) {
  const prev = extractProgressMetrics(existingPayload);
  const next = extractProgressMetrics(incomingPayload);
  if (!prev || !next) return null;
  if (prev.stage >= 2 && next.stage + 1 < prev.stage) {
    return `HighestStageCleared 倒退 (${prev.stage} -> ${next.stage})`;
  }
  if (prev.realm >= 2 && next.realm + 1 < prev.realm) {
    return `RealmLevel 倒退 (${prev.realm} -> ${next.realm})`;
  }
  if (prev.quest >= 5 && next.quest + 3 < prev.quest) {
    return `CurrentQuestIndex 倒退 (${prev.quest} -> ${next.quest})`;
  }
  if (prev.forge >= 3 && next.forge + 1 < prev.forge) {
    return `ForgeLevel 倒退 (${prev.forge} -> ${next.forge})`;
  }
  if (prev.kills >= 30 && next.kills < Math.floor(prev.kills * 0.5)) {
    return `TotalKills 异常骤降 (${prev.kills} -> ${next.kills})`;
  }
  return null;
}

async function maybeWriteSnapshot(existing, reason, now) {
  if (!existing || !existing.userId || existing.wiped) return false;
  const lastSnap = Number(existing.lastSnapshotAt || 0);
  const forceSnap = reason === 'wipe' || reason === 'force_overwrite';
  if (!forceSnap && now - lastSnap < SNAPSHOT_MIN_INTERVAL_MS) return false;
  try {
    await getDb().collection(HISTORY_COLLECTION).add({
      userId: existing.userId,
      reason,
      capturedAt: now,
      wipeEpoch: Number(existing.wipeEpoch || 0),
      updatedAt: Number(existing.updatedAt || 0),
      schemaVersion: Number(existing.schemaVersion || 0),
      payload: existing.payload || {},
    });
    return true;
  } catch (_) {
    // 历史快照集合首次未建或配额受限时静默降级，不阻断主存档写入
    return false;
  }
}

async function handlePull(req) {
  const { userId, platform } = await requireUser(req);
  const col = getCollection();
  const res = await col.where({ userId }).limit(1).get();
  const doc = (res && Array.isArray(res.data) && res.data[0]) || null;
  if (!doc) {
    return { userId, platform, exists: false, wiped: false, wipeEpoch: 0, schemaVersion: 0, updatedAt: 0, payload: {}, payloadKeys: [] };
  }
  const wipeEpoch = Number(doc.wipeEpoch || 0);
  const wiped = Boolean(doc.wiped);
  const payload = doc.payload || {};
  const payloadKeys = Array.isArray(doc.payloadKeys) ? doc.payloadKeys : Object.keys(payload);
  const hasPayload = !wiped && payloadKeys.length > 0 && Boolean(payload.save);
  return {
    userId,
    platform,
    exists: hasPayload,
    wiped,
    wipeEpoch,
    wipedAt: Number(doc.wipedAt || 0),
    schemaVersion: doc.schemaVersion || 0,
    updatedAt: doc.updatedAt || 0,
    payload: hasPayload ? payload : {},
    payloadKeys: hasPayload ? payloadKeys : [],
    clientFingerprint: doc.clientFingerprint || '',
  };
}

async function handlePush(req) {
  const { userId, platform } = await requireUser(req);
  const body = req.body || {};
  const schemaVersion = Number(body.schemaVersion);
  const updatedAt = Number(body.updatedAt);
  const baseRemoteUpdatedAt = Number(body.baseRemoteUpdatedAt || 0);
  const clientWipeEpoch = Number(body.wipeEpoch || 0);
  const payload = body.payload;
  const clientFingerprint = String(body.clientFingerprint || '').slice(0, 200);

  if (!Number.isFinite(schemaVersion) || schemaVersion <= 0) throw httpError(400, 'BAD_SCHEMA', 'schemaVersion 非法');
  if (!Number.isFinite(updatedAt) || updatedAt <= 0) throw httpError(400, 'BAD_UPDATED_AT', 'updatedAt 非法');
  if (!Number.isFinite(baseRemoteUpdatedAt) || baseRemoteUpdatedAt < 0) throw httpError(400, 'BAD_BASE_REMOTE', 'baseRemoteUpdatedAt 非法');
  if (!Number.isFinite(clientWipeEpoch) || clientWipeEpoch < 0) throw httpError(400, 'BAD_WIPE_EPOCH', 'wipeEpoch 非法');
  if (!payload || typeof payload !== 'object' || Array.isArray(payload)) throw httpError(400, 'BAD_PAYLOAD', 'payload 必须是 object');

  const size = Buffer.byteLength(JSON.stringify(payload), 'utf8');
  if (size > MAX_BYTES) throw httpError(413, 'PAYLOAD_TOO_LARGE', `payload 超限: ${size}B > ${MAX_BYTES}B`);
  for (const k of Object.keys(payload)) {
    if (typeof payload[k] !== 'string') throw httpError(400, 'BAD_PAYLOAD_VALUE', `payload[${k}] 必须是字符串`);
  }

  const col = getCollection();
  const existingRes = await col.where({ userId }).limit(1).get();
  const existing = (existingRes && Array.isArray(existingRes.data) && existingRes.data[0]) || null;
  const forceOverwrite = Boolean(body.forceOverwrite || body.forceWipe);
  const serverWipeEpoch = existing ? Number(existing.wipeEpoch || 0) : 0;

  // 分布式多端清档防复活铁闸：若服务端已发生更高代际清档（wipeEpoch 更大），严厉拦截任何旧终端/后台模拟器的陈旧回写！
  if (existing && !forceOverwrite && clientWipeEpoch < serverWipeEpoch) {
    const remotePayload = existing.wiped ? {} : (existing.payload || {});
    throw httpError(
      409,
      'WIPED_BY_OTHER_CLIENT',
      `该账号已在其它终端清档(serverEpoch=${serverWipeEpoch} > clientEpoch=${clientWipeEpoch})，拒绝旧档回写`,
      {
        wipeEpoch: serverWipeEpoch,
        wiped: Boolean(existing.wiped),
        wipedAt: Number(existing.wipedAt || 0),
        remote: {
          schemaVersion: existing.schemaVersion || 0,
          updatedAt: Number(existing.updatedAt || 0),
          wipeEpoch: serverWipeEpoch,
          wiped: Boolean(existing.wiped),
          payload: remotePayload,
          payloadKeys: Object.keys(remotePayload),
        },
      },
    );
  }

  if (existing && !forceOverwrite) {
    const prevUpdatedAt = Number(existing.updatedAt) || 0;
    if (!existing.wiped && (updatedAt < prevUpdatedAt || baseRemoteUpdatedAt < prevUpdatedAt)) {
      throw httpError(
        409,
        'STALE_UPDATE',
        `服务端已有更新版本 remote=${prevUpdatedAt} > local=${updatedAt}, base=${baseRemoteUpdatedAt}`,
        {
          wipeEpoch: serverWipeEpoch,
          remote: {
            schemaVersion: existing.schemaVersion || 0,
            updatedAt: prevUpdatedAt,
            wipeEpoch: serverWipeEpoch,
            wiped: false,
            payload: existing.payload || {},
            payloadKeys: Array.isArray(existing.payloadKeys) ? existing.payloadKeys : Object.keys(existing.payload || {}),
          },
        },
      );
    }
    // 服务端单调进度防回退熔断：严禁清缓存后的新号/低进度空档凭较新时间戳覆写老玩家云档！
    const regression = !existing.wiped ? detectProgressRegression(existing.payload, payload) : null;
    if (regression) {
      throw httpError(
        409,
        'STALE_UPDATE',
        `PROGRESS_REGRESSION: ${regression}`,
        {
          reason: 'PROGRESS_REGRESSION',
          wipeEpoch: serverWipeEpoch,
          remote: {
            schemaVersion: existing.schemaVersion || 0,
            updatedAt: prevUpdatedAt,
            wipeEpoch: serverWipeEpoch,
            wiped: false,
            payload: existing.payload || {},
            payloadKeys: Array.isArray(existing.payloadKeys) ? existing.payloadKeys : Object.keys(existing.payload || {}),
          },
        },
      );
    }
  }

  const nextWipeEpoch = forceOverwrite
    ? Math.max(serverWipeEpoch + 1, clientWipeEpoch)
    : Math.max(serverWipeEpoch, clientWipeEpoch);
  const mergedPayload = (forceOverwrite || (existing && existing.wiped))
    ? { ...payload }
    : { ...(existing && existing.payload ? existing.payload : {}), ...payload };
  const mergedKeys = Object.keys(mergedPayload);
  const mergedSize = Buffer.byteLength(JSON.stringify(mergedPayload), 'utf8');
  if (mergedSize > MAX_BYTES) throw httpError(413, 'PAYLOAD_TOO_LARGE', `payload 超限: ${mergedSize}B > ${MAX_BYTES}B`);

  const now = Date.now();
  const wroteSnap = existing ? await maybeWriteSnapshot(existing, forceOverwrite ? 'force_overwrite' : 'periodic', now) : false;
  const arenaProfile = extractArenaProfile(mergedPayload, userId, now);
  const docData = {
    userId,
    platform,
    schemaVersion,
    updatedAt,
    baseRemoteUpdatedAt,
    wipeEpoch: nextWipeEpoch,
    wiped: false,
    clientFingerprint,
    payload: mergedPayload,
    payloadKeys: mergedKeys,
    arenaPower: arenaProfile ? arenaProfile.power : 0,
    arenaProfile: arenaProfile || null,
    lastWriteAt: now,
    lastSnapshotAt: wroteSnap ? now : Number((existing && existing.lastSnapshotAt) || 0),
  };

  if (existing && existing._id) {
    await col.doc(existing._id).update(docData);
    return { userId, updatedAt, wipeEpoch: nextWipeEpoch, savedAt: now, mode: 'update', sizeBytes: mergedSize };
  }
  const addRes = await col.add(docData);
  return { userId, updatedAt, wipeEpoch: nextWipeEpoch, savedAt: now, mode: 'insert', sizeBytes: size, _id: addRes && (addRes.id || addRes._id) };
}

async function handleWipe(req) {
  const { userId, platform } = await requireUser(req);
  const body = req.body || {};
  const freshSave = typeof body.freshSave === 'string' && body.freshSave.length > 0 ? body.freshSave : '';
  if (freshSave && Buffer.byteLength(freshSave, 'utf8') > MAX_BYTES) {
    throw httpError(413, 'PAYLOAD_TOO_LARGE', 'freshSave 超限');
  }
  const schemaVersion = Number(body.schemaVersion) > 0 ? Number(body.schemaVersion) : 2;
  const clientFingerprint = String(body.clientFingerprint || '').slice(0, 200);

  const col = getCollection();
  const existingRes = await col.where({ userId }).limit(10).get();
  const docs = (existingRes && Array.isArray(existingRes.data)) ? existingRes.data : [];
  let maxEpoch = 0;
  for (const d of docs) {
    const ep = Number(d.wipeEpoch || 0);
    if (ep > maxEpoch) maxEpoch = ep;
  }
  const nextEpoch = maxEpoch + 1;
  const now = Date.now();
  if (docs[0]) await maybeWriteSnapshot(docs[0], 'wipe', now);
  const hasFresh = Boolean(freshSave);
  const freshPayload = hasFresh ? { save: freshSave } : {};

  // 先清理潜在重复文档，再以单调递增 wipeEpoch 原子覆写为清档墓碑/纯净初始档，彻底阻断其他在线终端旧档复活！
  if (docs.length > 1) {
    for (let i = 1; i < docs.length; i++) {
      if (docs[i] && docs[i]._id) await col.doc(docs[i]._id).remove();
    }
  }

  const freshArenaProfile = hasFresh ? extractArenaProfile(freshPayload, userId, now) : null;
  const tombstone = {
    userId,
    platform,
    schemaVersion,
    updatedAt: now,
    baseRemoteUpdatedAt: now,
    wipeEpoch: nextEpoch,
    wiped: !hasFresh,
    wipedAt: now,
    clientFingerprint,
    payload: freshPayload,
    payloadKeys: hasFresh ? ['save'] : [],
    arenaPower: freshArenaProfile ? freshArenaProfile.power : 0,
    arenaProfile: freshArenaProfile || null,
    lastWriteAt: now,
  };

  if (docs[0] && docs[0]._id) {
    await col.doc(docs[0]._id).set(tombstone);
  } else {
    await col.add(tombstone);
  }

  return {
    userId,
    platform,
    wiped: true,
    wipeEpoch: nextEpoch,
    updatedAt: now,
    deletedCount: docs.length,
    wipedAt: now,
  };
}

const ROUTES = {
  'GET /': async () => ({ ok: true, service: `${GAME_KEY}-api`, collection: COLLECTION_NAME, features: ['save', 'liveops', 'arena-rivals', 'leaderboard'], ts: Date.now() }),
  'GET /health': async () => ({ ok: true, service: `${GAME_KEY}-api`, collection: COLLECTION_NAME, features: ['save', 'liveops', 'arena-rivals', 'leaderboard'], ts: Date.now() }),
  'POST /health': async () => ({ ok: true, service: `${GAME_KEY}-api`, collection: COLLECTION_NAME, features: ['save', 'liveops', 'arena-rivals', 'leaderboard'], ts: Date.now() }),
  'GET /liveops/config': handleLiveOpsConfig,
  'POST /liveops/config': handleLiveOpsConfig,
  'POST /save/pull': handlePull,
  'POST /save/push': handlePush,
  'POST /save/wipe': handleWipe,
  'POST /arena/rivals': handleArenaRivals,
  'GET /leaderboard': handleLeaderboard,
  'POST /leaderboard': handleLeaderboard,
};

exports.main = async (event) => {
  try {
    if (event && String(event.httpMethod || '').toUpperCase() === 'OPTIONS') {
      return { statusCode: 204, headers: { ...CORS_HEADERS }, body: '', isBase64Encoded: false };
    }
    const req = parseEvent(event);
    const key = `${req.method} ${req.path}`;
    const handler = ROUTES[key];
    if (!handler) return respond(404, { ok: false, code: 'NOT_FOUND', error: `no route: ${key}` });
    const data = await handler(req);
    return respond(200, { ok: true, data });
  } catch (error) {
    const status = Number(error && error.status) || 500;
    const code = (error && error.code) || 'INTERNAL';
    const message = (error && error.message) || String(error);
    if (status >= 500) console.error(`[${GAME_KEY}-api] error:`, code, message);
    const out = { ok: false, code, error: message };
    if (error && error.data !== undefined) out.data = error.data;
    return respond(status, out);
  }
};
