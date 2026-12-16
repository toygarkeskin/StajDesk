import { describe, expect, it, vi } from 'vitest'
import { api } from '../api'
import { memoryKV } from './engine'
import { forgetLocalDevice, hasLocalDevice } from './logout'

describe('ortak bilgisayarda çıkış', () => {
  it('cihazı sunucudan kaldırır ve yerel veriyi siler', async () => {
    const del = vi.spyOn(api, 'del').mockResolvedValue(undefined as never)
    const kv = memoryKV()
    await kv.set('deviceId', 'd1')
    await kv.set('thread:x', { cursor: 1, messages: [] })
    expect(await hasLocalDevice('u', kv)).toBe(true)

    await forgetLocalDevice('u', kv)

    expect(del).toHaveBeenCalledWith('/e2ee/devices/d1')
    expect(await kv.get('thread:x')).toBeUndefined()
    expect(await hasLocalDevice('u', kv)).toBe(false)
  })

  it('sunucuya ulaşılamasa da yerel veriyi siler', async () => {
    vi.spyOn(api, 'del').mockRejectedValue(new Error('ağ yok'))
    const kv = memoryKV()
    await kv.set('deviceId', 'd1')

    await forgetLocalDevice('u', kv)

    expect(await kv.get('deviceId')).toBeUndefined()
  })
})
