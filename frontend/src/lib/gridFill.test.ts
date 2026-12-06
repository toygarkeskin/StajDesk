import { describe, expect, it } from 'vitest'
import { columnsFor, fillLastRow, placeDense } from './gridFill'

describe('placeDense (grid-auto-flow: dense ile aynı yerleşim)', () => {
  it('geniş kartı sığmadığı satırda atlar, sonraki küçük kart boşluğu doldurur', () => {
    // 3 sütun: A(2) satır 0'a, B(2) sığmaz → satır 1'e, C(1) satır 0'daki boşluğa
    const { at } = placeDense([2, 2, 1], 3)
    expect(at).toEqual([[0, 0], [1, 0], [0, 2]])
  })
})

describe('fillLastRow: son satırdaki boş sütunlar soldaki karta eklenir', () => {
  it('son satırda tek kart kalırsa tüm satırı kaplar', () => {
    expect(fillLastRow([2, 1, 1], 3)[2]).toBe(3)
  })
  it('son satırda iki kart + bir boşluk: sağdaki kart uzar', () => {
    expect(fillLastRow([1, 1, 1, 1, 1], 3)).toEqual([1, 1, 1, 1, 2])
  })
  it('dolu satır değişmez', () => {
    expect(fillLastRow([1, 1, 1], 3)).toEqual([1, 1, 1])
    expect(fillLastRow([2, 1], 3)).toEqual([2, 1])
  })
  it('dense ile ara boşluğu dolduran kart sayılırken son satır yine kapanır', () => {
    // A(2) satır 0, B(2) satır 1, C(1) satır 0 sağ boşluk → son satır: B + boş sütun → B 3 olur
    expect(fillLastRow([2, 2, 1], 3)).toEqual([2, 3, 1])
  })
  it('tek sütunda ve boş listede güvenli', () => {
    expect(fillLastRow([2, 1], 1)).toEqual([1, 1])
    expect(fillLastRow([], 4)).toEqual([])
  })
  it('sütundan geniş istenen span sütun sayısına kırpılır', () => {
    expect(fillLastRow([3, 1], 2)).toEqual([2, 2])
  })
})

describe('columnsFor', () => {
  it.each([
    [500, 1],
    [720, 2],
    [1100, 3],
    [1574, 4],
  ])('%ipx → %i sütun', (w, n) => expect(columnsFor(w)).toBe(n))
})
