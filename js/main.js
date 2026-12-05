import {
  worldToScreen,
  screenToWorld,
  dist,
  lerp,
  resolveCircleAABB,
  resolveCircleCircle,
} from './iso.js';
import {
  WALLS,
  PILLARS,
  STREETLAMPS,
  BRAZIERS,
  ACID_PUDDLES,
  GREEN_CRYSTAL,
  BARRELS,
  FENCES,
  GARGOYLES,
} from './map.js';
import {
  drawFloor,
  drawWall,
  drawPillar,
  drawStreetlamp,
  drawBrazier,
  drawBarrel,
  drawGreenCrystal,
  drawFence,
  drawGargoyle,
  drawLightingOverlay,
  drawPlayer,
  drawEnemy,
  drawAttacks,
  drawDamageNumbers,
} from './art.js';

const canvas = document.getElementById('gameCanvas');
const ctx = canvas.getContext('2d');

// Elementos do HUD
const energyFillEl = document.getElementById('energy-fill');
const energyTextEl = document.getElementById('energy-text');
const hpFillEl = document.getElementById('hp-fill');
const hpTextEl = document.getElementById('hp-text');
const despertarBoxEl = document.getElementById('despertar-box');
const despertarStatusEl = document.getElementById('despertar-status');
const overlayEl = document.getElementById('game-overlay');
const overlayTitleEl = document.getElementById('overlay-title');
const overlaySubtitleEl = document.getElementById('overlay-subtitle');
const restartBtn = document.getElementById('restart-btn');

let width = window.innerWidth;
let height = window.innerHeight;
function resize() {
  const dpr = Math.min(window.devicePixelRatio || 1, 2);
  width = window.innerWidth;
  height = window.innerHeight;
  canvas.width = width * dpr;
  canvas.height = height * dpr;
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
}
window.addEventListener('resize', resize);
resize();

// Áudio procedural discreto (Web Audio API)
let audioCtx = null;
function playSfx(kind) {
  try {
    if (!audioCtx) audioCtx = new (window.AudioContext || window.webkitAudioContext)();
    if (audioCtx.state === 'suspended') audioCtx.resume();
    const now = audioCtx.currentTime;
    const osc = audioCtx.createOscillator();
    const gain = audioCtx.createGain();
    osc.connect(gain);
    gain.connect(audioCtx.destination);

    if (kind === 'slash') {
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(340, now);
      osc.frequency.exponentialRampToValueAtTime(110, now + 0.12);
      gain.gain.setValueAtTime(0.08, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.13);
      osc.start(now);
      osc.stop(now + 0.14);
    } else if (kind === 'lance') {
      osc.type = 'sawtooth';
      osc.frequency.setValueAtTime(520, now);
      osc.frequency.exponentialRampToValueAtTime(160, now + 0.22);
      gain.gain.setValueAtTime(0.09, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.23);
      osc.start(now);
      osc.stop(now + 0.24);
    } else if (kind === 'despertar') {
      osc.type = 'sine';
      osc.frequency.setValueAtTime(220, now);
      osc.frequency.exponentialRampToValueAtTime(660, now + 0.35);
      gain.gain.setValueAtTime(0.11, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.4);
      osc.start(now);
      osc.stop(now + 0.42);
    } else if (kind === 'hit') {
      osc.type = 'square';
      osc.frequency.setValueAtTime(140, now);
      osc.frequency.exponentialRampToValueAtTime(55, now + 0.08);
      gain.gain.setValueAtTime(0.06, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.09);
      osc.start(now);
      osc.stop(now + 0.1);
    }
  } catch {
    // Ignora caso áudio esteja bloqueado
  }
}

// Estado do jogo
let state;
let nextEnemyId = 1;

function createInitialEnemies() {
  return [
    // Ghoul pálido perto do pilar esquerdo (00:00)
    {
      id: nextEnemyId++,
      kind: 'ghoul',
      x: 6.7,
      y: 8.3,
      r: 0.36,
      hp: 60,
      maxHp: 60,
      speed: 2.35,
      damage: 12,
      aggroRange: 5.5,
      aggro: false,
      alertTimer: 0,
      attackCooldown: 0,
      hitFlash: 0,
      vx: 0,
      vy: 0,
    },
    // Quimera de cauda vermelha na câmara superior esquerda (00:00-00:03)
    {
      id: nextEnemyId++,
      kind: 'chimera',
      x: 4.5,
      y: 6.0,
      r: 0.48,
      hp: 220,
      maxHp: 220,
      speed: 2.0,
      damage: 12,
      aggroRange: 4.2,
      aggro: false,
      alertTimer: 0,
      attackCooldown: 1.1,
      hitFlash: 0,
      vx: 0,
      vy: 0,
    },
    // Diabrete vermelho no canto superior direito (00:01-00:02)
    {
      id: nextEnemyId++,
      kind: 'imp',
      x: 6.4,
      y: 1.9,
      r: 0.34,
      hp: 85,
      maxHp: 85,
      speed: 2.2,
      damage: 10,
      aggroRange: 6.5,
      aggro: false,
      alertTimer: 0,
      attackCooldown: 0,
      hitFlash: 0,
      vx: 0,
      vy: 0,
    },
  ];
}

function resetGame() {
  const startScreen = worldToScreen(8.8, 6.7);
  state = {
    time: 0,
    gameOver: false,
    wave: 1,
    acidTickTimer: 0,
    player: {
      x: 8.8,
      y: 6.7,
      r: 0.34,
      hp: 90,
      maxHp: 90,
      energy: 100,
      maxEnergy: 100,
      speed: 3.6,
      aimScreenAngle: -Math.PI * 0.75,
      aimWorldX: 6.5,
      aimWorldY: 6.0,
      moving: false,
      hitFlash: 0,
      slashCooldown: 0,
      lanceCooldown: 0,
      dashCooldown: 0,
      dashTimer: 0,
      dashVx: 0,
      dashVy: 0,
    },
    despertar: {
      active: false,
      x: 8.8,
      y: 6.7,
      radius: 2.75,
      timer: 0,
      elapsed: 0,
      maxDuration: 6.0,
      cooldown: 0,
      maxCooldown: 9.0,
    },
    enemies: createInitialEnemies(),
    attacks: [],
    damageNumbers: [],
    camX: startScreen.x,
    camY: startScreen.y - 30,
    zoom: 1,
    targetZoom: 1,
  };
  overlayEl.classList.add('hidden');
  updateHud();
}

// Controles
const keys = new Set();
const mouse = { x: width * 0.4, y: height * 0.4 };

window.addEventListener('keydown', (e) => {
  const k = e.key.toLowerCase();
  keys.add(k);

  if (state.gameOver) {
    if (k === 'r') resetGame();
    return;
  }

  if (k === 'q' || k === 'r') {
    triggerDespertar();
  } else if (k === ' ' || k === 'e') {
    e.preventDefault();
    triggerLance();
  } else if (k === 'j') {
    triggerSlash();
  } else if (k === 'shift') {
    triggerDash();
  }
});

window.addEventListener('keyup', (e) => {
  keys.delete(e.key.toLowerCase());
});

canvas.addEventListener('mousemove', (e) => {
  mouse.x = e.clientX;
  mouse.y = e.clientY;
});

canvas.addEventListener('mousedown', (e) => {
  if (state.gameOver) return;
  if (e.button === 0) triggerSlash();
  if (e.button === 2) triggerLance();
});

canvas.addEventListener('contextmenu', (e) => e.preventDefault());
canvas.addEventListener('wheel', (e) => {
  e.preventDefault();
  const delta = e.deltaY > 0 ? -0.1 : 0.1;
  state.targetZoom = Math.min(1.45, Math.max(0.75, state.targetZoom + delta));
}, { passive: false });
restartBtn.addEventListener('click', resetGame);

function updateAim() {
  const worldMouse = screenToWorld(
    (mouse.x - width * 0.5) / state.zoom + state.camX,
    (mouse.y - height * 0.5) / state.zoom + state.camY
  );
  state.player.aimWorldX = worldMouse.x;
  state.player.aimWorldY = worldMouse.y;

  const ps = worldToScreen(state.player.x, state.player.y, 24);
  const sx = (ps.x - state.camX) * state.zoom + width * 0.5;
  const sy = (ps.y - state.camY) * state.zoom + height * 0.5;
  state.player.aimScreenAngle = Math.atan2(mouse.y - sy, mouse.x - sx);
}

function triggerDash() {
  const p = state.player;
  if (p.dashCooldown > 0) return;
  const dx = p.aimWorldX - p.x;
  const dy = p.aimWorldY - p.y;
  const len = Math.hypot(dx, dy) || 1;
  p.dashVx = (dx / len) * 11;
  p.dashVy = (dy / len) * 11;
  p.dashTimer = 0.14;
  p.dashCooldown = 0.85;
  playSfx('slash');
}

function triggerDespertar() {
  const d = state.despertar;
  if (d.active || d.cooldown > 0) return;
  d.active = true;
  d.x = state.player.x;
  d.y = state.player.y;
  d.timer = d.maxDuration;
  d.elapsed = 0;
  playSfx('despertar');
  updateHud();
}

function isInsideDespertar(wx, wy) {
  if (!state.despertar.active) return false;
  return dist(wx, wy, state.despertar.x, state.despertar.y) <= state.despertar.radius;
}

// Corte Arcano Ciano (00:04)
function triggerSlash() {
  const p = state.player;
  if (p.slashCooldown > 0) return;
  p.slashCooldown = 0.34;
  playSfx('slash');

  const aimScreen = p.aimScreenAngle;
  const radius = 1.95;
  state.attacks.push({
    kind: 'slash',
    x: p.x,
    y: p.y,
    radius,
    angle: aimScreen,
    timer: 0.22,
    duration: 0.22,
  });

  const baseDmg = isInsideDespertar(p.x, p.y) ? 26 : 20;
  const ps = worldToScreen(p.x, p.y, 0);

  for (const enemy of state.enemies) {
    const d = dist(p.x, p.y, enemy.x, enemy.y);
    if (d <= radius + enemy.r) {
      const es = worldToScreen(enemy.x, enemy.y, 0);
      const angToEnemy = Math.atan2(es.y - ps.y, es.x - ps.x);
      let diff = angToEnemy - aimScreen;
      while (diff > Math.PI) diff -= Math.PI * 2;
      while (diff < -Math.PI) diff += Math.PI * 2;
      if (Math.abs(diff) <= 1.25 || d < 0.9) {
        damageEnemy(enemy, baseDmg, p.x, p.y, 2.5);
      }
    }
  }
}

// Lança de Energia Prateada (00:02 - consome 25% da barra branca, causa 86-120 de dano)
function triggerLance() {
  const p = state.player;
  if (p.lanceCooldown > 0 || p.energy < 25) return;

  p.energy = Math.max(0, p.energy - 25);
  p.lanceCooldown = 0.48;
  playSfx('lance');

  const dx = p.aimWorldX - p.x;
  const dy = p.aimWorldY - p.y;
  const len = Math.hypot(dx, dy) || 1;
  const ux = dx / len;
  const uy = dy / len;
  const range = 6.2;

  const x1 = p.x + ux * 0.4;
  const y1 = p.y + uy * 0.4;
  const x2 = p.x + ux * range;
  const y2 = p.y + uy * range;

  state.attacks.push({
    kind: 'lance',
    x1,
    y1,
    x2,
    y2,
    timer: 0.24,
    duration: 0.24,
  });

  const empowered = isInsideDespertar(p.x, p.y);
  for (const enemy of state.enemies) {
    // Distância ponto-segmento no espaço do mundo
    const t = Math.max(
      0,
      Math.min(1, ((enemy.x - x1) * (x2 - x1) + (enemy.y - y1) * (y2 - y1)) / (range * range))
    );
    const projX = x1 + (x2 - x1) * t;
    const projY = y1 + (y2 - y1) * t;
    if (dist(enemy.x, enemy.y, projX, projY) <= enemy.r + 0.48) {
      const dmg = empowered ? 120 : 86;
      damageEnemy(enemy, dmg, p.x, p.y, 3.6);
    }
  }

  updateHud();
}

function damageEnemy(enemy, amount, srcX, srcY, knockback) {
  enemy.hp -= amount;
  enemy.hitFlash = 0.14;
  enemy.aggro = true;
  playSfx('hit');

  const dx = enemy.x - srcX;
  const dy = enemy.y - srcY;
  const d = Math.hypot(dx, dy) || 1;
  enemy.vx += (dx / d) * knockback;
  enemy.vy += (dy / d) * knockback;

  state.damageNumbers.push({
    x: enemy.x,
    y: enemy.y,
    z: 48,
    value: amount,
    color: amount >= 100 ? '#fff6b3' : '#ffffff',
    timer: 0.75,
    duration: 0.75,
  });
}

function damagePlayer(amount) {
  const p = state.player;
  if (state.gameOver) return;
  p.hp = Math.max(0, p.hp - amount);
  p.hitFlash = 0.18;
  playSfx('hit');

  state.damageNumbers.push({
    x: p.x,
    y: p.y,
    z: 52,
    value: `-${amount}`,
    color: '#ff6b6b',
    timer: 0.7,
    duration: 0.7,
  });

  if (p.hp <= 0) {
    state.gameOver = true;
    overlayTitleEl.textContent = 'VOCÊ CAIU';
    overlaySubtitleEl.textContent = 'Pressione R ou clique abaixo para tentar novamente';
    overlayEl.classList.remove('hidden');
  }
  updateHud();
}

function resolveWorldCollisions(entity) {
  for (const w of WALLS) {
    const res = resolveCircleAABB(entity.x, entity.y, entity.r, w.x, w.y, w.w, w.h);
    entity.x = res.x;
    entity.y = res.y;
  }
  for (const p of PILLARS) {
    const res = resolveCircleCircle(entity.x, entity.y, entity.r, p.x, p.y, p.r);
    entity.x = res.x;
    entity.y = res.y;
  }
}

function updateHud() {
  const p = state.player;
  const d = state.despertar;

  const pct = Math.round((p.energy / p.maxEnergy) * 100);
  energyFillEl.style.width = `${pct}%`;
  energyTextEl.textContent = `${pct}%`;

  const hpPct = Math.max(0, (p.hp / p.maxHp) * 100);
  hpFillEl.style.width = `${hpPct}%`;
  hpTextEl.textContent = `${Math.ceil(p.hp)}/${p.maxHp}`;

  despertarBoxEl.classList.remove('ready', 'active');
  if (d.active) {
    despertarBoxEl.classList.add('active');
    despertarStatusEl.textContent = `${d.timer.toFixed(1)}s`;
  } else if (d.cooldown > 0) {
    despertarStatusEl.textContent = `${Math.ceil(d.cooldown)}s`;
  } else {
    despertarBoxEl.classList.add('ready');
    despertarStatusEl.textContent = 'pronto';
  }
}

function update(dt) {
  state.time += dt;
  const p = state.player;

  if (state.gameOver) return;

  updateAim();

  // Cooldowns do jogador
  p.slashCooldown = Math.max(0, p.slashCooldown - dt);
  p.lanceCooldown = Math.max(0, p.lanceCooldown - dt);
  p.dashCooldown = Math.max(0, p.dashCooldown - dt);
  p.hitFlash = Math.max(0, p.hitFlash - dt);

  // Regeneração sutil de energia
  const regenRate = isInsideDespertar(p.x, p.y) ? 10 : 5;
  if (p.energy < p.maxEnergy) {
    p.energy = Math.min(p.maxEnergy, p.energy + regenRate * dt);
  }

  // Movimento WASD alinhado à tela isométrica
  let sx = 0;
  let sy = 0;
  if (keys.has('w') || keys.has('arrowup')) sy -= 1;
  if (keys.has('s') || keys.has('arrowdown')) sy += 1;
  if (keys.has('a') || keys.has('arrowleft')) sx -= 1;
  if (keys.has('d') || keys.has('arrowright')) sx += 1;

  if (p.dashTimer > 0) {
    p.dashTimer -= dt;
    p.x += p.dashVx * dt;
    p.y += p.dashVy * dt;
    p.moving = true;
  } else if (sx !== 0 || sy !== 0) {
    // Converte vetor de tela para espaço do mundo isométrico
    const wx = sx * 0.5 + sy;
    const wy = -sx * 0.5 + sy;
    const len = Math.hypot(wx, wy) || 1;
    p.x += (wx / len) * p.speed * dt;
    p.y += (wy / len) * p.speed * dt;
    p.moving = true;
  } else {
    p.moving = false;
  }

  resolveWorldCollisions(p);

  // Dano das poças ácidas se pisar dentro
  let inAcid = false;
  for (const puddle of ACID_PUDDLES) {
    const nx = (p.x - puddle.x) / puddle.rx;
    const ny = (p.y - puddle.y) / puddle.ry;
    if (nx * nx + ny * ny <= 0.85) {
      inAcid = true;
      break;
    }
  }
  if (inAcid) {
    state.acidTickTimer += dt;
    if (state.acidTickTimer >= 0.65) {
      state.acidTickTimer = 0;
      damagePlayer(5);
    }
  } else {
    state.acidTickTimer = 0.35;
  }

  // Atualiza DESPERTAR
  const d = state.despertar;
  if (d.active) {
    d.timer -= dt;
    d.elapsed += dt;
    if (d.timer <= 0) {
      d.active = false;
      d.cooldown = d.maxCooldown;
    }
  } else if (d.cooldown > 0) {
    d.cooldown = Math.max(0, d.cooldown - dt);
  }

  // Atualiza inimigos
  for (let i = state.enemies.length - 1; i >= 0; i--) {
    const e = state.enemies[i];
    if (e.hp <= 0) {
      state.enemies.splice(i, 1);
      continue;
    }

    e.hitFlash = Math.max(0, e.hitFlash - dt);
    e.attackCooldown = Math.max(0, e.attackCooldown - dt);
    e.alertTimer = Math.max(0, e.alertTimer - dt);

    // Knockback decrescente
    e.x += e.vx * dt;
    e.y += e.vy * dt;
    e.vx *= Math.pow(0.05, dt);
    e.vy *= Math.pow(0.05, dt);

    const dToPlayer = dist(e.x, e.y, p.x, p.y);
    if (!e.aggro && dToPlayer <= e.aggroRange) {
      e.aggro = true;
      e.alertTimer = 1.1;
    }

    if (e.aggro) {
      if (dToPlayer > e.r + p.r + 0.15) {
        const dx = p.x - e.x;
        const dy = p.y - e.y;
        e.x += (dx / dToPlayer) * e.speed * dt;
        e.y += (dy / dToPlayer) * e.speed * dt;
      } else if (e.attackCooldown <= 0) {
        e.attackCooldown = 1.05;
        damagePlayer(e.damage);
      }
    }

    resolveWorldCollisions(e);
  }

  // Nova onda se limpar todos os inimigos
  if (state.enemies.length === 0) {
    state.wave += 1;
    state.enemies = createInitialEnemies();
    for (const e of state.enemies) {
      e.maxHp = Math.round(e.maxHp * (1 + (state.wave - 1) * 0.15));
      e.hp = e.maxHp;
    }
  }

  // Atualiza ataques visuais e números de dano
  for (let i = state.attacks.length - 1; i >= 0; i--) {
    state.attacks[i].timer -= dt;
    if (state.attacks[i].timer <= 0) state.attacks.splice(i, 1);
  }

  for (let i = state.damageNumbers.length - 1; i >= 0; i--) {
    const n = state.damageNumbers[i];
    n.timer -= dt;
    n.z += 28 * dt;
    if (n.timer <= 0) state.damageNumbers.splice(i, 1);
  }

  // Câmera suave seguindo o jogador + zoom suave
  const targetScreen = worldToScreen(p.x, p.y);
  state.camX = lerp(state.camX, targetScreen.x, 1 - Math.pow(0.01, dt));
  state.camY = lerp(state.camY, targetScreen.y - 24, 1 - Math.pow(0.01, dt));
  state.zoom = lerp(state.zoom, state.targetZoom, 1 - Math.pow(0.001, dt));

  updateHud();
}

function render() {
  ctx.fillStyle = '#090a0f';
  ctx.fillRect(0, 0, width, height);

  ctx.save();
  ctx.translate(width * 0.5, height * 0.5);
  ctx.scale(state.zoom, state.zoom);
  ctx.translate(-state.camX, -state.camY);

  // 1. Piso, detalhes, poças e círculo arcano
  drawFloor(ctx, state.time, state.despertar);

  // 2. Ordenação por profundidade (Painter's Algorithm isométrico)
  const renderables = [];

  for (const w of WALLS) {
    const sortKey = w.x + w.w * 0.5 + (w.y + w.h * 0.5);
    renderables.push({ sortKey, draw: () => drawWall(ctx, w) });
  }
  for (const p of PILLARS) {
    renderables.push({ sortKey: p.x + p.y, draw: () => drawPillar(ctx, p) });
  }
  for (const l of STREETLAMPS) {
    renderables.push({ sortKey: l.x + l.y, draw: () => drawStreetlamp(ctx, l, state.time) });
  }
  for (const b of BRAZIERS) {
    renderables.push({ sortKey: b.x + b.y, draw: () => drawBrazier(ctx, b, state.time) });
  }
  for (const bar of BARRELS) {
    renderables.push({ sortKey: bar.x + bar.y, draw: () => drawBarrel(ctx, bar) });
  }
  for (const f of FENCES) {
    renderables.push({ sortKey: f.x + f.y + f.len * 0.5, draw: () => drawFence(ctx, f) });
  }
  for (const g of GARGOYLES) {
    renderables.push({ sortKey: g.x + g.y, draw: () => drawGargoyle(ctx, g) });
  }

  renderables.push({
    sortKey: GREEN_CRYSTAL.x + GREEN_CRYSTAL.y + 0.5,
    draw: () => drawGreenCrystal(ctx, GREEN_CRYSTAL, state.time),
  });

  renderables.push({
    sortKey: state.player.x + state.player.y,
    draw: () => drawPlayer(ctx, state.player, state.time),
  });

  for (const e of state.enemies) {
    renderables.push({
      sortKey: e.x + e.y,
      draw: () => drawEnemy(ctx, e, state.time),
    });
  }

  renderables.sort((a, b) => a.sortKey - b.sortKey);
  for (const item of renderables) item.draw();

  // 3. Efeitos de ataque e números flutuantes
  drawAttacks(ctx, state.attacks);
  drawDamageNumbers(ctx, state.damageNumbers);

  ctx.restore();

  // 4. Iluminação aditiva dos postes, braseiros e cristal
  drawLightingOverlay(
    ctx,
    width,
    height,
    state.camX,
    state.camY,
    STREETLAMPS,
    BRAZIERS,
    GREEN_CRYSTAL
  );
}

let lastTime = performance.now();
function loop(now) {
  const dt = Math.min(0.05, (now - lastTime) / 1000);
  lastTime = now;
  update(dt);
  render();
  requestAnimationFrame(loop);
}

resetGame();
requestAnimationFrame(loop);
