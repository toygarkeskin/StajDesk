/**
 * Dengeli kart ızgarası için saf yerleşim hesabı.
 *
 * CSS Grid `grid-auto-flow: dense` kartları sırayla "ilk uyan boşluğa" yerleştirir ama son satırda kalan
 * boş sütunları dolduramaz (ör. 3 sütunda 2 kart → sağda boş bir sütun). Bu işlev tarayıcıyla aynı yerleşimi
 * benzeterek son satırdaki boşlukları hesaplar ve soldaki karta ekler; böylece her satır kenardan kenara dolar.
 */

/** Kartları yoğun (dense) akışla yerleştirir; her kartın [satır, başlangıç sütunu] konumunu ve doluluk matrisini döndürür. */
export function placeDense(spans: number[], cols: number) {
  const grid: number[][] = []
  const at: Array<[number, number]> = []
  const free = (r: number, c: number, s: number) => {
    const row = grid[r]
    if (!row) return true
    for (let k = c; k < c + s; k++) if (row[k] !== undefined && row[k] !== -1) return false
    return true
  }
  spans.forEach((raw, i) => {
    const s = Math.max(1, Math.min(raw, cols))
    for (let r = 0; ; r++) {
      let placed = false
      for (let c = 0; c + s <= cols; c++) {
        if (!free(r, c, s)) continue
        grid[r] ??= Array<number>(cols).fill(-1)
        for (let k = c; k < c + s; k++) grid[r][k] = i
        at[i] = [r, c]
        placed = true
        break
      }
      if (placed) break
    }
  })
  return { grid, at }
}

/**
 * Son satırdaki boş hücre dizilerini, hemen solundaki karta ekleyerek kapatır.
 * Başka satırlarda kalan boşluklara (nadir, kartlar sığmadığında) dokunmaz.
 */
export function fillLastRow(spans: number[], cols: number): number[] {
  const out = spans.map((s) => Math.max(1, Math.min(s, cols)))
  if (out.length === 0 || cols < 2) return out
  const { grid } = placeDense(out, cols)
  const last = grid[grid.length - 1]
  if (!last) return out
  let c = 0
  while (c < cols) {
    if (last[c] !== -1) { c++; continue }
    let end = c
    while (end < cols && last[end] === -1) end++
    const owner = c > 0 ? last[c - 1] : -1
    if (owner >= 0) out[owner] += end - c
    c = end
  }
  return out
}

/** Kapsayıcı genişliğinden sütun sayısı: her sütun en az `minCol` px, aralar `gap` px. */
export function columnsFor(width: number, minCol = 320, gap = 16) {
  return Math.max(1, Math.floor((width + gap) / (minCol + gap)))
}
