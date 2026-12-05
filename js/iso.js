// Projeção isométrica 2:1 idêntica à perspectiva do vídeo
export const TILE_W = 86;
export const TILE_H = 43;
export const Z_SCALE = 1.0;

export function worldToScreen(wx, wy, wz = 0) {
  return {
    x: (wx - wy) * (TILE_W * 0.5),
    y: (wx + wy) * (TILE_H * 0.5) - wz * Z_SCALE,
  };
}

export function screenToWorld(sx, sy) {
  const hw = TILE_W * 0.5;
  const hh = TILE_H * 0.5;
  const wx = (sx / hw + sy / hh) * 0.5;
  const wy = (sy / hh - sx / hw) * 0.5;
  return { x: wx, y: wy };
}

export function dist(ax, ay, bx, by) {
  return Math.hypot(bx - ax, by - ay);
}

export function clamp(v, min, max) {
  return v < min ? min : v > max ? max : v;
}

export function lerp(a, b, t) {
  return a + (b - a) * t;
}

// Resolve colisão de círculo (entidade) contra retângulo AABB no espaço do mundo
export function resolveCircleAABB(cx, cy, r, rx, ry, rw, rh) {
  const closestX = clamp(cx, rx, rx + rw);
  const closestY = clamp(cy, ry, ry + rh);
  const dx = cx - closestX;
  const dy = cy - closestY;
  const d2 = dx * dx + dy * dy;

  if (d2 >= r * r) return { x: cx, y: cy, hit: false };

  const d = Math.sqrt(d2);
  if (d > 1e-5) {
    const overlap = r - d;
    return {
      x: cx + (dx / d) * overlap,
      y: cy + (dy / d) * overlap,
      hit: true,
    };
  }

  // Centro dentro do retângulo: empurra para a borda mais próxima
  const left = cx - rx;
  const right = rx + rw - cx;
  const top = cy - ry;
  const bottom = ry + rh - cy;
  const minSide = Math.min(left, right, top, bottom);
  if (minSide === left) return { x: rx - r, y: cy, hit: true };
  if (minSide === right) return { x: rx + rw + r, y: cy, hit: true };
  if (minSide === top) return { x: cx, y: ry - r, hit: true };
  return { x: cx, y: ry + rh + r, hit: true };
}

// Resolve colisão círculo-círculo (pilares pretos / entidades)
export function resolveCircleCircle(cx, cy, cr, px, py, pr) {
  const dx = cx - px;
  const dy = cy - py;
  const d = Math.hypot(dx, dy);
  const minDist = cr + pr;
  if (d >= minDist) return { x: cx, y: cy, hit: false };
  if (d < 1e-5) return { x: cx + minDist, y: cy, hit: true };
  const overlap = minDist - d;
  return {
    x: cx + (dx / d) * overlap,
    y: cy + (dy / d) * overlap,
    hit: true,
  };
}
