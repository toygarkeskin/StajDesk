import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ATTEMPT_KEY, fetchRemoteVersion, shouldOffer, startUpdate, verifyAfterReload } from './updateCheck'

/** Basit sessionStorage taklidi (jsdom'unkini kirletmeden) */
function memory(): Pick<Storage, 'getItem' | 'setItem' | 'removeItem'> {
  const m = new Map<string, string>()
  return { getItem: (k) => m.get(k) ?? null, setItem: (k, v) => void m.set(k, v), removeItem: (k) => void m.delete(k) }
}

describe('shouldOffer', () => {
  it('çalışan sürüm güncelse bildirim yok', () => expect(shouldOffer('1.1.0', '1.1.0', null)).toBe(false))
  it('yayımlanan sürüm daha eskiyse bildirim yok', () => expect(shouldOffer('1.1.0', '1.0.0', null)).toBe(false))
  it('daha yeni sürümde bildirim var', () => expect(shouldOffer('1.1.0', '1.2.0', null)).toBe(true))
  it('"Hayır" denen sürüm için tekrar gösterilmez', () => expect(shouldOffer('1.1.0', '1.2.0', '1.2.0')).toBe(false))
  it('"Hayır" denen sürümden sonra daha yeni bir sürüm çıkarsa yeniden gösterilir', () => expect(shouldOffer('1.1.0', '1.3.0', '1.2.0')).toBe(true))
})

describe('startUpdate / verifyAfterReload: sonsuz yenileme döngüsü olmaz', () => {
  it('1. deneme normal, 2. deneme önbellek aşan yenileme, sonra vazgeçer', () => {
    const s = memory()
    expect(startUpdate('2.0.0', s)).toBe('reload')
    expect(startUpdate('2.0.0', s)).toBe('reload-bust')
    expect(startUpdate('2.0.0', s)).toBe('give-up')
  })
  it('yeni bir hedef sürümde deneme sayacı sıfırlanır', () => {
    const s = memory()
    startUpdate('2.0.0', s); startUpdate('2.0.0', s)
    expect(startUpdate('2.1.0', s)).toBe('reload')
  })
  it('yenilemeden sonra hedefe ulaşıldıysa başarı bildirilir', () => {
    const s = memory()
    startUpdate('2.0.0', s)
    expect(verifyAfterReload('2.0.0', s)).toEqual({ updatedTo: '2.0.0' })
    expect(verifyAfterReload('2.1.0', s)).toEqual({ updatedTo: '2.0.0' }) // hedeften yeni de olsa
  })
  it('ilk denemeden sonra hâlâ eskiyse beklenir (yeniden sorulur), iki denemeden sonra başarısız sayılır', () => {
    const s = memory()
    startUpdate('2.0.0', s)
    expect(verifyAfterReload('1.1.0', s)).toEqual({})
    startUpdate('2.0.0', s)
    expect(verifyAfterReload('1.1.0', s)).toEqual({ failed: '2.0.0' })
  })
  it('kayıt yoksa ya da bozuksa hiçbir şey söylemez ve hata vermez', () => {
    const s = memory()
    expect(verifyAfterReload('1.1.0', s)).toEqual({})
    s.setItem(ATTEMPT_KEY, '{bozuk')
    expect(verifyAfterReload('1.1.0', s)).toEqual({})
  })
  it('depolama hata verse bile (gizli mod) çalışır', () => {
    const broken = { getItem: () => { throw new Error('x') }, setItem: () => { throw new Error('x') }, removeItem: () => { throw new Error('x') } }
    expect(() => startUpdate('2.0.0', broken)).not.toThrow()
    expect(verifyAfterReload('1.1.0', broken)).toEqual({})
  })
})

describe('fetchRemoteVersion', () => {
  beforeEach(() => vi.restoreAllMocks())
  afterEach(() => vi.unstubAllGlobals())
  const stub = (impl: () => Promise<unknown>) => vi.stubGlobal('fetch', vi.fn(impl))

  it('geçerli yanıtı okur ve önbelleğe almadan ister', async () => {
    stub(async () => ({ ok: true, json: async () => ({ version: '1.2.0', releasedAt: '2026-12-06' }) }))
    expect(await fetchRemoteVersion()).toEqual({ version: '1.2.0', releasedAt: '2026-12-06' })
    expect(fetch).toHaveBeenCalledWith('/version.json', expect.objectContaining({ cache: 'no-store' }))
  })
  it.each([
    ['ağ hatası', () => Promise.reject(new Error('offline'))],
    ['HTTP hatası', async () => ({ ok: false, json: async () => ({}) })],
    ['bozuk JSON', async () => ({ ok: true, json: async () => { throw new Error('json') } })],
    ['sürüm alanı yok', async () => ({ ok: true, json: async () => ({}) })],
    ['geçersiz sürüm', async () => ({ ok: true, json: async () => ({ version: 'yeni' }) })],
  ])('%s → null (bildirim gösterilmez, uygulama etkilenmez)', async (_n, impl) => {
    stub(impl as () => Promise<unknown>)
    expect(await fetchRemoteVersion()).toBeNull()
  })
})
