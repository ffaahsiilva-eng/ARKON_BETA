import { worldToScreen, TILE_W, TILE_H } from './iso.js';
import {
  MAP_SIZE,
  WALLS,
  ACID_PUDDLES,
  SEWER_GRATE,
  FLOOR_SIGIL,
  FLOOR_DETAILS,
} from './map.js';

const INK = '#0a0b0f';

// Desenha um polígono a partir de pontos de tela
function poly(ctx, pts, fill, stroke = INK, lineWidth = 2) {
  ctx.beginPath();
  ctx.moveTo(pts[0].x, pts[0].y);
  for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y);
  ctx.closePath();
  if (fill) {
    ctx.fillStyle = fill;
    ctx.fill();
  }
  if (stroke) {
    ctx.strokeStyle = stroke;
    ctx.lineWidth = lineWidth;
    ctx.lineJoin = 'round';
    ctx.stroke();
  }
}

// Desenha o piso isométrico completo, detalhes no chão, poças e círculo arcano
export function drawFloor(ctx, time, despertarCircle) {
  // Base escura da laje
  const c0 = worldToScreen(0, 0);
  const c1 = worldToScreen(MAP_SIZE, 0);
  const c2 = worldToScreen(MAP_SIZE, MAP_SIZE);
  const c3 = worldToScreen(0, MAP_SIZE);

  poly(ctx, [c0, c1, c2, c3], '#2c303a', INK, 3);

  // Grade de azulejos 1x1
  ctx.save();
  ctx.strokeStyle = 'rgba(12, 14, 18, 0.55)';
  ctx.lineWidth = 1.2;
  for (let i = 1; i < MAP_SIZE; i++) {
    const a = worldToScreen(i, 0);
    const b = worldToScreen(i, MAP_SIZE);
    ctx.beginPath();
    ctx.moveTo(a.x, a.y);
    ctx.lineTo(b.x, b.y);
    ctx.stroke();

    const c = worldToScreen(0, i);
    const d = worldToScreen(MAP_SIZE, i);
    ctx.beginPath();
    ctx.moveTo(c.x, c.y);
    ctx.lineTo(d.x, d.y);
    ctx.stroke();
  }
  ctx.restore();

  // Rachaduras e manchas sutis
  ctx.save();
  for (const d of FLOOR_DETAILS) {
    const p = worldToScreen(d.x, d.y);
    if (d.kind === 'stain') {
      ctx.fillStyle = 'rgba(18, 20, 26, 0.35)';
      ctx.beginPath();
      ctx.ellipse(p.x, p.y, 14, 7, 0.2, 0, Math.PI * 2);
      ctx.fill();
    } else {
      ctx.strokeStyle = 'rgba(12, 13, 18, 0.65)';
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      ctx.moveTo(p.x - 8, p.y - 3);
      ctx.lineTo(p.x, p.y + 1);
      ctx.lineTo(p.x + 9, p.y - 2);
      ctx.stroke();
    }
  }
  ctx.restore();

  // Símbolo ocultista gravado no piso (câmara superior)
  drawFloorSigil(ctx, FLOOR_SIGIL.x, FLOOR_SIGIL.y);

  // Grade de esgoto
  drawSewerGrate(ctx, SEWER_GRATE.x, SEWER_GRATE.y, SEWER_GRATE.size);

  // Poças tóxicas verde-limão
  for (let i = 0; i < ACID_PUDDLES.length; i++) {
    drawAcidPuddle(ctx, ACID_PUDDLES[i], time, i);
  }

  // Círculo arcano do DESPERTAR no chão (exatamente como em 00:01 - 00:04)
  if (despertarCircle && despertarCircle.active) {
    drawDespertarCircle(ctx, despertarCircle, time);
  }
}

function drawFloorSigil(ctx, wx, wy) {
  const p = worldToScreen(wx, wy);
  ctx.save();
  ctx.translate(p.x, p.y);
  ctx.scale(1, 0.5);
  ctx.strokeStyle = 'rgba(12, 13, 18, 0.72)';
  ctx.lineWidth = 2.2;

  ctx.beginPath();
  ctx.arc(0, 0, 26, 0, Math.PI * 2);
  ctx.stroke();

  ctx.beginPath();
  ctx.arc(0, 0, 20, 0, Math.PI * 2);
  ctx.stroke();

  // Estrela / pentagrama interno
  ctx.beginPath();
  for (let i = 0; i < 5; i++) {
    const a1 = (i * 2 * Math.PI) / 5 - Math.PI / 2;
    const a2 = (((i + 2) % 5) * 2 * Math.PI) / 5 - Math.PI / 2;
    ctx.moveTo(Math.cos(a1) * 20, Math.sin(a1) * 20);
    ctx.lineTo(Math.cos(a2) * 20, Math.sin(a2) * 20);
  }
  ctx.stroke();
  ctx.restore();
}

function drawSewerGrate(ctx, wx, wy, size) {
  const half = size * 0.5;
  const p0 = worldToScreen(wx - half, wy - half);
  const p1 = worldToScreen(wx + half, wy - half);
  const p2 = worldToScreen(wx + half, wy + half);
  const p3 = worldToScreen(wx - half, wy + half);

  poly(ctx, [p0, p1, p2, p3], '#1b1d24', INK, 2);

  // Barras da grade
  ctx.save();
  ctx.strokeStyle = '#474c59';
  ctx.lineWidth = 2;
  for (let t = 0.2; t <= 0.81; t += 0.2) {
    const a = worldToScreen(wx - half + size * t, wy - half + 0.06);
    const b = worldToScreen(wx - half + size * t, wy + half - 0.06);
    ctx.beginPath();
    ctx.moveTo(a.x, a.y);
    ctx.lineTo(b.x, b.y);
    ctx.stroke();
  }
  ctx.restore();
}

function drawAcidPuddle(ctx, puddle, time, idx) {
  const p = worldToScreen(puddle.x, puddle.y);
  const rx = puddle.rx * 44;
  const ry = puddle.ry * 22;
  const pulse = 1 + Math.sin(time * 2.4 + idx * 1.7) * 0.025;

  ctx.save();
  ctx.translate(p.x, p.y);

  // Halo verde suave
  const grad = ctx.createRadialGradient(0, 0, rx * 0.3, 0, 0, rx * 1.35);
  grad.addColorStop(0, 'rgba(130, 230, 60, 0.28)');
  grad.addColorStop(1, 'rgba(130, 230, 60, 0)');
  ctx.fillStyle = grad;
  ctx.beginPath();
  ctx.ellipse(0, 0, rx * 1.35, ry * 1.35, 0, 0, Math.PI * 2);
  ctx.fill();

  // Corpo principal verde-limão
  ctx.fillStyle = '#92d645';
  ctx.strokeStyle = '#1d2b12';
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.ellipse(0, 0, rx * pulse, ry * pulse, 0.1, 0, Math.PI * 2);
  ctx.fill();
  ctx.stroke();

  // Bolhas/manchas escuras internas como no vídeo
  ctx.fillStyle = '#2d4718';
  ctx.beginPath();
  ctx.ellipse(-rx * 0.3, ry * 0.15, rx * 0.16, ry * 0.16, 0, 0, Math.PI * 2);
  ctx.ellipse(rx * 0.28, -ry * 0.1, rx * 0.12, ry * 0.12, 0.3, 0, Math.PI * 2);
  ctx.fill();

  // Bolha animada
  const bPhase = (time * 0.8 + idx * 0.5) % 1;
  ctx.fillStyle = '#c5f77c';
  ctx.beginPath();
  ctx.arc(Math.sin(idx + time) * 8, -bPhase * 4, 2.5 * (1 - bPhase * 0.5), 0, Math.PI * 2);
  ctx.fill();

  ctx.restore();
}

function drawDespertarCircle(ctx, circle, time) {
  const p = worldToScreen(circle.x, circle.y);
  const alpha = Math.min(1, circle.timer / 0.4) * Math.min(1, (circle.maxDuration - circle.elapsed + 0.3) / 0.3);
  const radius = circle.radius * (TILE_W * 0.5); // ~130px no eixo X
  const rot = time * 0.35;

  ctx.save();
  ctx.translate(p.x, p.y);
  ctx.scale(1, 0.5);
  ctx.globalAlpha = Math.max(0.15, alpha);

  // Brilho ciano no piso
  const glow = ctx.createRadialGradient(0, 0, radius * 0.1, 0, 0, radius * 1.15);
  glow.addColorStop(0, 'rgba(56, 189, 248, 0.30)');
  glow.addColorStop(0.7, 'rgba(34, 211, 238, 0.15)');
  glow.addColorStop(1, 'rgba(34, 211, 238, 0)');
  ctx.fillStyle = glow;
  ctx.beginPath();
  ctx.arc(0, 0, radius * 1.15, 0, Math.PI * 2);
  ctx.fill();

  ctx.strokeStyle = '#5ee2ff';
  ctx.shadowColor = '#22d3ee';
  ctx.shadowBlur = 12;

  // Anel externo
  ctx.lineWidth = 4;
  ctx.beginPath();
  ctx.arc(0, 0, radius, 0, Math.PI * 2);
  ctx.stroke();

  // Anel intermediário
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  ctx.arc(0, 0, radius * 0.82, 0, Math.PI * 2);
  ctx.stroke();

  // Anel interno
  ctx.lineWidth = 3;
  ctx.beginPath();
  ctx.arc(0, 0, radius * 0.38, 0, Math.PI * 2);
  ctx.stroke();

  // Runas e marcações rotativas entre os anéis
  ctx.save();
  ctx.rotate(rot);
  ctx.lineWidth = 2.5;
  for (let i = 0; i < 12; i++) {
    const a = (i * Math.PI * 2) / 12;
    ctx.beginPath();
    ctx.moveTo(Math.cos(a) * radius * 0.84, Math.sin(a) * radius * 0.84);
    ctx.lineTo(Math.cos(a) * radius * 0.97, Math.sin(a) * radius * 0.97);
    ctx.stroke();
  }
  ctx.restore();

  // Cruz "X" central brilhante (visível em 00:01 - 00:04)
  ctx.lineWidth = 5;
  const cr = radius * 0.28;
  ctx.beginPath();
  ctx.moveTo(-cr, -cr);
  ctx.lineTo(cr, cr);
  ctx.moveTo(cr, -cr);
  ctx.lineTo(-cr, cr);
  ctx.stroke();

  ctx.restore();
}

// Desenha uma caixa/parede isométrica
export function drawWall(ctx, wall) {
  const { x, y, w, h, height } = wall;
  const b0 = worldToScreen(x, y, 0);
  const b1 = worldToScreen(x + w, y, 0);
  const b2 = worldToScreen(x + w, y + h, 0);
  const b3 = worldToScreen(x, y + h, 0);

  const t0 = worldToScreen(x, y, height);
  const t1 = worldToScreen(x + w, y, height);
  const t2 = worldToScreen(x + w, y + h, height);
  const t3 = worldToScreen(x, y + h, height);

  const topColor = wall.kind === 'inner' ? '#6b655a' : '#4a4e5a';
  const leftColor = wall.kind === 'inner' ? '#4a453e' : '#31343e';
  const rightColor = wall.kind === 'inner' ? '#585249' : '#3b3f4b';

  // Face esquerda-frontal (b3 -> b2 -> t2 -> t3)
  poly(ctx, [b3, b2, t2, t3], leftColor, INK, 2);
  // Face direita-frontal (b2 -> b1 -> t1 -> t2)
  poly(ctx, [b2, b1, t1, t2], rightColor, INK, 2);
  // Topo
  poly(ctx, [t0, t1, t2, t3], topColor, INK, 2);
}

// Pilar cilíndrico preto (como os 2 cilindros pretos no vídeo)
export function drawPillar(ctx, pillar) {
  const base = worldToScreen(pillar.x, pillar.y, 0);
  const top = worldToScreen(pillar.x, pillar.y, pillar.height);
  const rx = pillar.r * 38;
  const ry = pillar.r * 19;

  ctx.save();
  // Sombra no chão
  ctx.fillStyle = 'rgba(0, 0, 0, 0.42)';
  ctx.beginPath();
  ctx.ellipse(base.x + 8, base.y + 4, rx * 1.15, ry * 1.1, 0, 0, Math.PI * 2);
  ctx.fill();

  // Corpo do cilindro preto
  ctx.fillStyle = '#07080b';
  ctx.strokeStyle = '#030305';
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.moveTo(base.x - rx, base.y);
  ctx.lineTo(top.x - rx, top.y);
  ctx.ellipse(top.x, top.y, rx, ry, 0, Math.PI, 0, false);
  ctx.lineTo(base.x + rx, base.y);
  ctx.ellipse(base.x, base.y, rx, ry, 0, 0, Math.PI, false);
  ctx.closePath();
  ctx.fill();
  ctx.stroke();

  // Reflexo sutil na borda superior
  ctx.strokeStyle = 'rgba(130, 145, 170, 0.22)';
  ctx.lineWidth = 1.5;
  ctx.beginPath();
  ctx.ellipse(top.x, top.y, rx - 1, ry - 1, 0, 0, Math.PI * 2);
  ctx.stroke();

  ctx.restore();
}

// Poste gótico com lanterna quente
export function drawStreetlamp(ctx, lamp, time) {
  const base = worldToScreen(lamp.x, lamp.y, 0);
  const top = worldToScreen(lamp.x, lamp.y, 82);
  const flicker = 1 + Math.sin(time * 7 + lamp.x) * 0.04;

  ctx.save();
  // Sombra da base
  ctx.fillStyle = 'rgba(0, 0, 0, 0.4)';
  ctx.beginPath();
  ctx.ellipse(base.x, base.y + 2, 10, 5, 0, 0, Math.PI * 2);
  ctx.fill();

  // Haste de ferro
  ctx.strokeStyle = INK;
  ctx.lineWidth = 6;
  ctx.beginPath();
  ctx.moveTo(base.x, base.y);
  ctx.lineTo(top.x, top.y + 12);
  ctx.stroke();

  ctx.strokeStyle = '#3b404c';
  ctx.lineWidth = 3;
  ctx.beginPath();
  ctx.moveTo(base.x, base.y);
  ctx.lineTo(top.x, top.y + 12);
  ctx.stroke();

  // Lanterna
  ctx.fillStyle = '#ffd166';
  ctx.strokeStyle = INK;
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.rect(top.x - 8, top.y - 6, 16, 18);
  ctx.fill();
  ctx.stroke();

  // Chapéu da lanterna
  poly(
    ctx,
    [
      { x: top.x - 11, y: top.y - 6 },
      { x: top.x + 11, y: top.y - 6 },
      { x: top.x, y: top.y - 16 },
    ],
    '#282b34',
    INK,
    2
  );

  // Brilho interno da chama
  ctx.fillStyle = `rgba(255, 240, 175, ${0.85 * flicker})`;
  ctx.beginPath();
  ctx.arc(top.x, top.y + 3, 5 * flicker, 0, Math.PI * 2);
  ctx.fill();
  ctx.restore();
}

// Braseiro com fogo
export function drawBrazier(ctx, brazier, time) {
  const base = worldToScreen(brazier.x, brazier.y, 0);
  const bowl = worldToScreen(brazier.x, brazier.y, 26);

  ctx.save();
  // Sombra
  ctx.fillStyle = 'rgba(0, 0, 0, 0.42)';
  ctx.beginPath();
  ctx.ellipse(base.x, base.y + 3, 16, 8, 0, 0, Math.PI * 2);
  ctx.fill();

  // Tripé
  ctx.strokeStyle = '#252830';
  ctx.lineWidth = 4;
  ctx.beginPath();
  ctx.moveTo(base.x - 10, base.y);
  ctx.lineTo(bowl.x - 4, bowl.y + 4);
  ctx.moveTo(base.x + 10, base.y);
  ctx.lineTo(bowl.x + 4, bowl.y + 4);
  ctx.moveTo(base.x, base.y + 4);
  ctx.lineTo(bowl.x, bowl.y + 6);
  ctx.stroke();

  // Bacia
  ctx.fillStyle = '#2d3038';
  ctx.strokeStyle = INK;
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.ellipse(bowl.x, bowl.y, 16, 8, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.stroke();

  // Chamas animadas
  const f1 = Math.sin(time * 9 + brazier.x) * 3;
  const f2 = Math.cos(time * 11 + brazier.y) * 2.5;
  ctx.fillStyle = '#ff7b1c';
  ctx.beginPath();
  ctx.moveTo(bowl.x - 11, bowl.y);
  ctx.quadraticCurveTo(bowl.x - 4, bowl.y - 24 + f1, bowl.x + f2, bowl.y - 30);
  ctx.quadraticCurveTo(bowl.x + 10, bowl.y - 18 - f1, bowl.x + 11, bowl.y);
  ctx.closePath();
  ctx.fill();

  ctx.fillStyle = '#ffe066';
  ctx.beginPath();
  ctx.moveTo(bowl.x - 6, bowl.y);
  ctx.quadraticCurveTo(bowl.x, bowl.y - 18 - f2, bowl.x + 6, bowl.y);
  ctx.closePath();
  ctx.fill();
  ctx.restore();
}

export function drawBarrel(ctx, barrel) {
  const b = worldToScreen(barrel.x, barrel.y, 0);
  ctx.save();
  ctx.fillStyle = 'rgba(0,0,0,0.4)';
  ctx.beginPath();
  ctx.ellipse(b.x, b.y + 2, 13, 6, 0, 0, Math.PI * 2);
  ctx.fill();

  ctx.fillStyle = '#6b472b';
  ctx.strokeStyle = INK;
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.roundRect(b.x - 10, b.y - 22, 20, 22, 4);
  ctx.fill();
  ctx.stroke();

  ctx.strokeStyle = '#2b2d34';
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.moveTo(b.x - 10, b.y - 15);
  ctx.lineTo(b.x + 10, b.y - 15);
  ctx.moveTo(b.x - 10, b.y - 7);
  ctx.lineTo(b.x + 10, b.y - 7);
  ctx.stroke();

  ctx.fillStyle = '#7c5333';
  ctx.beginPath();
  ctx.ellipse(b.x, b.y - 22, 10, 4.5, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.strokeStyle = INK;
  ctx.stroke();
  ctx.restore();
}

export function drawGreenCrystal(ctx, crystal, time) {
  const p = worldToScreen(crystal.x, crystal.y, 18);
  const pulse = 0.85 + Math.sin(time * 3) * 0.15;

  ctx.save();
  // Pedestal de pedra/musgo
  ctx.fillStyle = '#3a4a38';
  ctx.strokeStyle = INK;
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.ellipse(p.x, p.y + 8, 18, 9, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.stroke();

  // Halo esmeralda
  const g = ctx.createRadialGradient(p.x, p.y - 10, 4, p.x, p.y - 10, 48 * pulse);
  g.addColorStop(0, 'rgba(110, 255, 130, 0.45)');
  g.addColorStop(1, 'rgba(110, 255, 130, 0)');
  ctx.fillStyle = g;
  ctx.beginPath();
  ctx.arc(p.x, p.y - 10, 48 * pulse, 0, Math.PI * 2);
  ctx.fill();

  // Cristais
  poly(
    ctx,
    [
      { x: p.x - 7, y: p.y + 4 },
      { x: p.x - 2, y: p.y - 24 },
      { x: p.x + 5, y: p.y - 18 },
      { x: p.x + 7, y: p.y + 4 },
    ],
    '#79e86d',
    INK,
    2
  );
  poly(
    ctx,
    [
      { x: p.x - 13, y: p.y + 5 },
      { x: p.x - 10, y: p.y - 10 },
      { x: p.x - 5, y: p.y + 4 },
    ],
    '#52c449',
    INK,
    1.8
  );
  ctx.restore();
}

export function drawFence(ctx, fence) {
  const a = worldToScreen(fence.x, fence.y, 48);
  const b = worldToScreen(fence.x, fence.y + fence.len, 48);
  ctx.save();
  ctx.strokeStyle = INK;
  ctx.lineWidth = 3;
  for (let i = 0; i <= 4; i++) {
    const t = i / 4;
    const px = a.x + (b.x - a.x) * t;
    const py = a.y + (b.y - a.y) * t;
    ctx.beginPath();
    ctx.moveTo(px, py);
    ctx.lineTo(px, py - 22);
    ctx.stroke();
  }
  ctx.beginPath();
  ctx.moveTo(a.x, a.y - 16);
  ctx.lineTo(b.x, b.y - 16);
  ctx.moveTo(a.x, a.y - 7);
  ctx.lineTo(b.x, b.y - 7);
  ctx.stroke();
  ctx.restore();
}

export function drawGargoyle(ctx, g) {
  const p = worldToScreen(g.x, g.y, 26);
  ctx.save();
  poly(
    ctx,
    [
      { x: p.x - 8, y: p.y + 12 },
      { x: p.x + 8, y: p.y + 12 },
      { x: p.x + 12, y: p.y - 10 },
      { x: p.x, y: p.y - 20 },
      { x: p.x - 10, y: p.y - 8 },
    ],
    '#525663',
    INK,
    2
  );
  ctx.restore();
}

// Camada de iluminação ambiente + pontos de luz quentes/verdes
export function drawLightingOverlay(ctx, width, height, camX, camY, lamps, braziers, crystal) {
  ctx.save();
  ctx.globalCompositeOperation = 'lighter';

  for (const lamp of lamps) {
    const p = worldToScreen(lamp.x, lamp.y, 20);
    const sx = p.x - camX + width * 0.5;
    const sy = p.y - camY + height * 0.5;
    const grad = ctx.createRadialGradient(sx, sy, 8, sx, sy, lamp.radius);
    grad.addColorStop(0, 'rgba(255, 195, 95, 0.26)');
    grad.addColorStop(0.45, 'rgba(255, 165, 70, 0.10)');
    grad.addColorStop(1, 'rgba(255, 150, 50, 0)');
    ctx.fillStyle = grad;
    ctx.beginPath();
    ctx.arc(sx, sy, lamp.radius, 0, Math.PI * 2);
    ctx.fill();
  }

  for (const b of braziers) {
    const p = worldToScreen(b.x, b.y, 18);
    const sx = p.x - camX + width * 0.5;
    const sy = p.y - camY + height * 0.5;
    const grad = ctx.createRadialGradient(sx, sy, 6, sx, sy, b.radius);
    grad.addColorStop(0, 'rgba(255, 155, 55, 0.30)');
    grad.addColorStop(0.5, 'rgba(255, 110, 35, 0.11)');
    grad.addColorStop(1, 'rgba(255, 90, 20, 0)');
    ctx.fillStyle = grad;
    ctx.beginPath();
    ctx.arc(sx, sy, b.radius, 0, Math.PI * 2);
    ctx.fill();
  }

  if (crystal) {
    const p = worldToScreen(crystal.x, crystal.y, 14);
    const sx = p.x - camX + width * 0.5;
    const sy = p.y - camY + height * 0.5;
    const grad = ctx.createRadialGradient(sx, sy, 4, sx, sy, crystal.radius);
    grad.addColorStop(0, 'rgba(110, 255, 130, 0.22)');
    grad.addColorStop(1, 'rgba(110, 255, 130, 0)');
    ctx.fillStyle = grad;
    ctx.beginPath();
    ctx.arc(sx, sy, crystal.radius, 0, Math.PI * 2);
    ctx.fill();
  }

  ctx.restore();
}

// Jogador: caçador/arcanista de sobretudo longo e chapéu/capuz com alabarda
export function drawPlayer(ctx, player, time) {
  const p = worldToScreen(player.x, player.y, 0);
  const bob = player.moving ? Math.abs(Math.sin(time * 12)) * 3.5 : Math.sin(time * 3) * 1;
  const stride = player.moving ? Math.sin(time * 12) * 5 : 0;

  ctx.save();
  ctx.translate(p.x, p.y);

  // Sombra
  ctx.fillStyle = 'rgba(0, 0, 0, 0.45)';
  ctx.beginPath();
  ctx.ellipse(0, 2, 16, 8, 0, 0, Math.PI * 2);
  ctx.fill();

  const flash = player.hitFlash > 0;

  // Pernas / botas
  ctx.strokeStyle = INK;
  ctx.lineWidth = 4;
  ctx.beginPath();
  ctx.moveTo(-5, -8);
  ctx.lineTo(-6 - stride * 0.5, 1);
  ctx.moveTo(5, -8);
  ctx.lineTo(6 + stride * 0.5, 1);
  ctx.stroke();

  // Sobretudo longo cinza-amarronzado
  poly(
    ctx,
    [
      { x: -13, y: -4 - bob },
      { x: -9, y: -34 - bob },
      { x: 9, y: -34 - bob },
      { x: 14, y: -4 - bob },
      { x: 4, y: -7 - bob },
      { x: -4, y: -2 - bob },
    ],
    flash ? '#ff9999' : '#736c63',
    INK,
    2
  );

  // Ombreiras / capa
  poly(
    ctx,
    [
      { x: -12, y: -33 - bob },
      { x: 0, y: -39 - bob },
      { x: 12, y: -33 - bob },
      { x: 8, y: -23 - bob },
      { x: -8, y: -23 - bob },
    ],
    flash ? '#ffb3b3' : '#5e5850',
    INK,
    2
  );

  // Cabeça / chapéu-capuz
  ctx.fillStyle = flash ? '#ffd6d6' : '#4a453f';
  ctx.strokeStyle = INK;
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.arc(0, -42 - bob, 8.5, 0, Math.PI * 2);
  ctx.fill();
  ctx.stroke();

  // Aba do chapéu / capuz apontado
  poly(
    ctx,
    [
      { x: -12, y: -43 - bob },
      { x: 0, y: -51 - bob },
      { x: 12, y: -43 - bob },
      { x: 0, y: -40 - bob },
    ],
    '#3c3833',
    INK,
    1.8
  );

  // Arma (lança/alabarda apontada para o cursor)
  const dirX = Math.cos(player.aimScreenAngle);
  const dirY = Math.sin(player.aimScreenAngle);
  const handX = dirX * 8;
  const handY = -26 - bob + dirY * 6;
  const tipX = handX + dirX * 36;
  const tipY = handY + dirY * 36;

  ctx.strokeStyle = INK;
  ctx.lineWidth = 4.5;
  ctx.beginPath();
  ctx.moveTo(handX - dirX * 14, handY - dirY * 14);
  ctx.lineTo(tipX, tipY);
  ctx.stroke();

  ctx.strokeStyle = '#9aa3b2';
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.moveTo(handX - dirX * 14, handY - dirY * 14);
  ctx.lineTo(tipX, tipY);
  ctx.stroke();

  // Ponta da lança
  const perpX = -dirY;
  const perpY = dirX;
  poly(
    ctx,
    [
      { x: tipX + dirX * 11, y: tipY + dirY * 11 },
      { x: tipX + perpX * 4, y: tipY + perpY * 4 },
      { x: tipX - perpX * 4, y: tipY - perpY * 4 },
    ],
    '#d8dee9',
    INK,
    1.6
  );

  ctx.restore();
}

// Desenha inimigos (Ghoul pálido, Quimera de cauda vermelha, Diabrete vermelho)
export function drawEnemy(ctx, enemy, time) {
  const p = worldToScreen(enemy.x, enemy.y, 0);
  const bob = Math.abs(Math.sin(time * 9 + enemy.id)) * 2.5;
  const flash = enemy.hitFlash > 0;

  ctx.save();
  ctx.translate(p.x, p.y);

  // Sombra
  ctx.fillStyle = 'rgba(0, 0, 0, 0.44)';
  ctx.beginPath();
  ctx.ellipse(0, 2, enemy.kind === 'chimera' ? 22 : 14, enemy.kind === 'chimera' ? 11 : 7, 0, 0, Math.PI * 2);
  ctx.fill();

  if (enemy.kind === 'ghoul') {
    // Ghoul pálido curvado
    const skin = flash ? '#ffffff' : '#c9c6bd';
    // Pernas
    ctx.strokeStyle = INK;
    ctx.lineWidth = 3.5;
    ctx.beginPath();
    ctx.moveTo(-5, -10);
    ctx.lineTo(-8, 0);
    ctx.moveTo(5, -10);
    ctx.lineTo(8, 0);
    ctx.stroke();

    // Tanga escura + tronco curvado
    poly(
      ctx,
      [
        { x: -10, y: -12 - bob },
        { x: -7, y: -27 - bob },
        { x: 9, y: -28 - bob },
        { x: 11, y: -11 - bob },
      ],
      skin,
      INK,
      2
    );
    poly(
      ctx,
      [
        { x: -9, y: -13 - bob },
        { x: 10, y: -13 - bob },
        { x: 8, y: -7 - bob },
        { x: -7, y: -7 - bob },
      ],
      '#3a3734',
      INK,
      1.6
    );
    // Cabeça
    ctx.fillStyle = skin;
    ctx.strokeStyle = INK;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(4, -32 - bob, 7.5, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();

    // Braço com garra
    ctx.strokeStyle = skin;
    ctx.lineWidth = 3;
    ctx.beginPath();
    ctx.moveTo(6, -24 - bob);
    ctx.lineTo(15, -15 - bob);
    ctx.stroke();
  } else if (enemy.kind === 'chimera') {
    // Besta / Quimera bege com cauda vermelha curvada (00:00 - 00:04)
    const body = flash ? '#ffffff' : '#c7b299';
    const red = flash ? '#ffd6d6' : '#c93838';

    // Cauda/crista vermelha curvada
    ctx.strokeStyle = INK;
    ctx.lineWidth = 9;
    ctx.lineCap = 'round';
    ctx.beginPath();
    ctx.moveTo(-6, -20 - bob);
    ctx.quadraticCurveTo(-24, -52 - bob, 4, -58 - bob);
    ctx.stroke();

    ctx.strokeStyle = red;
    ctx.lineWidth = 5.5;
    ctx.beginPath();
    ctx.moveTo(-6, -20 - bob);
    ctx.quadraticCurveTo(-24, -52 - bob, 4, -58 - bob);
    ctx.stroke();

    // Corpo musculoso
    poly(
      ctx,
      [
        { x: -18, y: -10 - bob },
        { x: -14, y: -30 - bob },
        { x: 12, y: -32 - bob },
        { x: 20, y: -14 - bob },
        { x: 8, y: -6 - bob },
      ],
      body,
      INK,
      2.2
    );

    // Cabeça com chifres/garras
    ctx.fillStyle = body;
    ctx.strokeStyle = INK;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(14, -27 - bob, 9, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();

    // Patas
    ctx.strokeStyle = INK;
    ctx.lineWidth = 4;
    ctx.beginPath();
    ctx.moveTo(-10, -10);
    ctx.lineTo(-14, 1);
    ctx.moveTo(12, -10);
    ctx.lineTo(16, 1);
    ctx.stroke();
  } else {
    // Diabrete vermelho (canto superior direito 00:01-00:02)
    const imp = flash ? '#ffffff' : '#d62828';
    poly(
      ctx,
      [
        { x: -10, y: -6 - bob },
        { x: -8, y: -28 - bob },
        { x: 8, y: -28 - bob },
        { x: 10, y: -6 - bob },
      ],
      imp,
      INK,
      2
    );
    // Chifres
    poly(
      ctx,
      [
        { x: -6, y: -28 - bob },
        { x: -11, y: -38 - bob },
        { x: -2, y: -30 - bob },
      ],
      '#f77f00',
      INK,
      1.6
    );
    poly(
      ctx,
      [
        { x: 6, y: -28 - bob },
        { x: 11, y: -38 - bob },
        { x: 2, y: -30 - bob },
      ],
      '#f77f00',
      INK,
      1.6
    );
  }

  // Barra de HP vermelha acima da cabeça (como no vídeo)
  if (enemy.hp < enemy.maxHp || enemy.aggro) {
    const bw = enemy.kind === 'chimera' ? 42 : 32;
    const bh = 5;
    const by = enemy.kind === 'chimera' ? -66 : -48;
    ctx.fillStyle = '#141418';
    ctx.fillRect(-bw * 0.5 - 1, by - 1, bw + 2, bh + 2);
    ctx.fillStyle = '#3a3a40';
    ctx.fillRect(-bw * 0.5, by, bw, bh);
    ctx.fillStyle = '#e04242';
    ctx.fillRect(-bw * 0.5, by, bw * Math.max(0, enemy.hp / enemy.maxHp), bh);
  }

  // Ícone de alerta "!" vermelho (como no vídeo em 00:00)
  if (enemy.alertTimer > 0) {
    ctx.fillStyle = '#ff3b3b';
    ctx.strokeStyle = INK;
    ctx.lineWidth = 3;
    ctx.font = 'bold 18px sans-serif';
    ctx.textAlign = 'center';
    ctx.strokeText('!', 0, -56);
    ctx.fillText('!', 0, -56);
  }

  ctx.restore();
}

// Lança prateada perfurante (00:02) e arco de corte ciano (00:04)
export function drawAttacks(ctx, attacks) {
  for (const atk of attacks) {
    const progress = 1 - atk.timer / atk.duration;
    const alpha = Math.max(0, 1 - progress * progress);

    if (atk.kind === 'lance') {
      const start = worldToScreen(atk.x1, atk.y1, 26);
      const end = worldToScreen(atk.x2, atk.y2, 26);

      ctx.save();
      ctx.globalAlpha = alpha;
      ctx.lineCap = 'round';

      // Brilho ciano-prateado externo
      ctx.strokeStyle = 'rgba(170, 225, 255, 0.55)';
      ctx.lineWidth = 14 * (1 - progress * 0.5);
      ctx.beginPath();
      ctx.moveTo(start.x, start.y);
      ctx.lineTo(end.x, end.y);
      ctx.stroke();

      // Núcleo branco/prata afiado
      ctx.strokeStyle = '#ffffff';
      ctx.lineWidth = 5 * (1 - progress * 0.4);
      ctx.beginPath();
      ctx.moveTo(start.x, start.y);
      ctx.lineTo(end.x, end.y);
      ctx.stroke();

      // Ponta de lança
      const ang = Math.atan2(end.y - start.y, end.x - start.x);
      ctx.translate(end.x, end.y);
      ctx.rotate(ang);
      ctx.fillStyle = '#ffffff';
      ctx.beginPath();
      ctx.moveTo(16, 0);
      ctx.lineTo(-8, -7);
      ctx.lineTo(-4, 0);
      ctx.lineTo(-8, 7);
      ctx.closePath();
      ctx.fill();
      ctx.restore();
    } else if (atk.kind === 'slash') {
      const center = worldToScreen(atk.x, atk.y, 20);
      ctx.save();
      ctx.translate(center.x, center.y);
      ctx.scale(1, 0.56);
      ctx.globalAlpha = alpha;

      const r = atk.radius * 46;
      const startAng = atk.angle - 1.05;
      const endAng = atk.angle + 1.05;

      // Halo azul-ciano
      ctx.strokeStyle = '#38bdf8';
      ctx.shadowColor = '#22d3ee';
      ctx.shadowBlur = 16;
      ctx.lineWidth = 14 * (1 - progress * 0.45);
      ctx.beginPath();
      ctx.arc(0, 0, r, startAng, endAng);
      ctx.stroke();

      // Núcleo claro do corte
      ctx.strokeStyle = '#e0f7ff';
      ctx.lineWidth = 5 * (1 - progress * 0.5);
      ctx.beginPath();
      ctx.arc(0, 0, r, startAng + 0.12, endAng - 0.12);
      ctx.stroke();
      ctx.restore();
    }
  }
}

export function drawDamageNumbers(ctx, numbers) {
  ctx.save();
  ctx.font = 'bold 17px "Segoe UI", sans-serif';
  ctx.textAlign = 'center';
  for (const n of numbers) {
    const p = worldToScreen(n.x, n.y, n.z);
    ctx.globalAlpha = Math.max(0, n.timer / n.duration);
    ctx.strokeStyle = '#08090d';
    ctx.lineWidth = 3.5;
    ctx.strokeText(String(n.value), p.x, p.y);
    ctx.fillStyle = n.color || '#ffffff';
    ctx.fillText(String(n.value), p.x, p.y);
  }
  ctx.restore();
}
