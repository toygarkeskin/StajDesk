import { describe, expect, it } from 'vitest'
import { compareVersions, isNewer, parseVersion, withV } from './version'

describe('sürüm karşılaştırma', () => {
  it.each([
    ['1.2.3', [1, 2, 3]],
    ['v1.0.0', [1, 0, 0]],
    [' 10.20.30 ', [10, 20, 30]],
  ])('%s ayrıştırılır', (v, expected) => expect(parseVersion(v)).toEqual(expected))

  it.each(['', '1', '1.2', '1.2.3.4', '1.2.x', '1.2.3-beta', 'abc', 'v'])('geçersiz sürüm reddedilir: "%s"', (v) => expect(parseVersion(v)).toBeNull())

  it('sayısal karşılaştırır (1.10.0 > 1.9.0), metin gibi değil', () => {
    expect(compareVersions('1.10.0', '1.9.0')).toBeGreaterThan(0)
    expect(compareVersions('2.0.0', '1.99.99')).toBeGreaterThan(0)
    expect(compareVersions('1.0.0', '1.0.1')).toBeLessThan(0)
    expect(compareVersions('1.2.3', 'v1.2.3')).toBe(0)
    expect(compareVersions('1.2.3', 'x')).toBeNull()
  })

  it('isNewer yalnızca kesin yeniyi onaylar; eşit, eski ve geçersiz sürüm yeni değildir', () => {
    expect(isNewer('1.1.0', '1.0.9')).toBe(true)
    expect(isNewer('1.1.0', '1.1.0')).toBe(false)
    expect(isNewer('1.0.0', '1.1.0')).toBe(false)
    expect(isNewer('bozuk', '1.0.0')).toBe(false)
    expect(isNewer('1.0.0', 'bozuk')).toBe(false)
  })

  it('withV tek v ön eki ekler', () => {
    expect(withV('1.2.3')).toBe('v1.2.3')
    expect(withV('v1.2.3')).toBe('v1.2.3')
  })
})
