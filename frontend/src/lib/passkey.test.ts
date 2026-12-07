import { describe, expect, it } from 'vitest'
import { b64uToBuf, bufToB64u, toCoseParams } from './passkey'

describe('COSE algoritma dönüşümü', () => {
  it('sunucunun gönderdiği algoritma adlarını sayısal kimliğe çevirir', () => {
    const out = toCoseParams([{ type: 'public-key', alg: 'EdDSA' }, { type: 'public-key', alg: 'ES256' }, { type: 'public-key', alg: 'RS256' }, { type: 'public-key', alg: 'PS512' }])
    expect(out.map((p) => p.alg)).toEqual([-8, -7, -257, -39])
    expect(out.every((p) => p.type === 'public-key')).toBe(true)
  })
  it('sayısal değeri korur, bilinmeyen adı atar', () => {
    expect(toCoseParams([{ type: 'public-key', alg: -7 }, { type: 'public-key', alg: 'BILINMEYEN' }])).toEqual([{ type: 'public-key', alg: -7 }])
  })
})

describe('base64url dönüşümü', () => {
  it('gidiş dönüşte baytları korur (URL-güvenli, dolgusuz)', () => {
    const bytes = new Uint8Array([0, 250, 251, 252, 253, 254, 255, 62, 63])
    const s = bufToB64u(bytes.buffer)!
    expect(s).not.toMatch(/[+/=]/)
    expect([...new Uint8Array(b64uToBuf(s))]).toEqual([...bytes])
  })

  it('boş değerde null döner', () => {
    expect(bufToB64u(null)).toBeNull()
  })

  it('dolgusuz girdiyi çözer', () => {
    expect([...new Uint8Array(b64uToBuf('AQID'))]).toEqual([1, 2, 3])
    expect([...new Uint8Array(b64uToBuf('AQI'))]).toEqual([1, 2])
  })
})
