import { describe, expect, it, vi } from 'vitest'

describe('test kurulumu', () => {
  it('ResizeObserver, testin taklidi kaldırıldıktan sonra da tanımlıdır', () => {
    vi.stubGlobal('ResizeObserver', class { observe() {} })
    vi.unstubAllGlobals()
    // Eskiden burada "ResizeObserver is not defined" çıkıyordu (geç kalan efektler yüzünden aralıklı test hatası).
    expect(typeof ResizeObserver).toBe('function')
    expect(() => new ResizeObserver(() => {}).observe(document.body)).not.toThrow()
  })
})
