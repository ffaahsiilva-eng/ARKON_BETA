// Definição do mapa da masmorra idêntico ao vídeo

export const MAP_SIZE = 14;

// Paredes (AABB no espaço do mundo: x, y, w, h, height em pixels)
export const WALLS = [
  // Paredes externas (perímetro da arena)
  { x: 0, y: 0, w: 14, h: 0.6, height: 76, kind: 'outer' },       // Topo-direita
  { x: 0, y: 0, w: 0.6, h: 14, height: 76, kind: 'outer' },       // Topo-esquerda
  { x: 0, y: 13.4, w: 14, h: 0.6, height: 52, kind: 'parapet' },  // Fundo-esquerda
  { x: 13.4, y: 0, w: 0.6, h: 14, height: 52, kind: 'parapet' },  // Fundo-direita

  // Muro divisor central (separa a câmara superior/esquerda do corredor inferior)
  { x: 7.9, y: 8.5, w: 0.55, h: 4.9, height: 56, kind: 'inner' }, // Segmento esquerdo
  { x: 7.9, y: 1.9, w: 0.55, h: 4.2, height: 56, kind: 'inner' }, // Segmento direito
];

// Pilares cilíndricos pretos (obstáculos sólidos com colisão)
export const PILLARS = [
  { x: 5.7, y: 8.9, r: 0.52, height: 68 },
  { x: 5.2, y: 3.1, r: 0.52, height: 68 },
];

// Postes de luz góticos com iluminação quente
export const STREETLAMPS = [
  { x: 8.85, y: 5.95, radius: 225 },
  { x: 9.0, y: 3.15, radius: 225 },
];

// Braseiros com fogo na câmara superior esquerda
export const BRAZIERS = [
  { x: 2.3, y: 8.6, radius: 205 },
  { x: 3.7, y: 6.9, radius: 205 },
];

// Poças tóxicas verde-limão
export const ACID_PUDDLES = [
  { x: 10.65, y: 6.0, rx: 0.85, ry: 0.68 },
  { x: 11.45, y: 4.65, rx: 0.82, ry: 0.64 },
];

// Grade de esgoto no piso
export const SEWER_GRATE = { x: 10.85, y: 7.65, size: 0.9 };

// Símbolo ocultista / pentagrama gravado no chão
export const FLOOR_SIGIL = { x: 6.2, y: 4.6, r: 0.85 };

// Cristal verde brilhante na borda inferior
export const GREEN_CRYSTAL = { x: 12.6, y: 9.8, radius: 135 };

// Barris de madeira no canto direito
export const BARRELS = [
  { x: 12.1, y: 1.25 },
  { x: 12.75, y: 1.65 },
  { x: 12.35, y: 2.05 },
];

// Grades de ferro e gárgulas decorativas na mureta externa
export const FENCES = [
  { x: 13.3, y: 7.1, len: 1.3 },
];

export const GARGOYLES = [
  { x: 13.7, y: 5.1 },
  { x: 13.7, y: 11.4 },
];

// Rachaduras e musgo determinísticos nos azulejos
export const FLOOR_DETAILS = (() => {
  const details = [];
  for (let gx = 1; gx < 13; gx++) {
    for (let gy = 1; gy < 13; gy++) {
      const hash = ((gx * 73856093) ^ (gy * 19349663)) >>> 0;
      if (hash % 5 === 0) {
        details.push({
          x: gx + ((hash % 60) / 100),
          y: gy + (((hash >> 4) % 60) / 100),
          kind: hash % 2 === 0 ? 'crack' : 'stain',
          seed: hash,
        });
      }
    }
  }
  return details;
})();
