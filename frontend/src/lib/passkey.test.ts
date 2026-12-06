import { describe, expect, it } from 'vitest'
import { b64uToBuf, bufToB64u } from './passkey'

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
