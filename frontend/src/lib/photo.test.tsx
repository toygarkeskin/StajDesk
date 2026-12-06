import { renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { _resetPhotoCache, usePhotoUrl } from './photo'

const get = vi.fn()
vi.mock('./api', () => ({ http: { get: (...a: unknown[]) => get(...a) } }))

describe('usePhotoUrl', () => {
  beforeEach(() => {
    get.mockReset()
    _resetPhotoCache()
    URL.createObjectURL = vi.fn(() => 'blob:foto')
  })

  it('fotoğraf kimliği yoksa istek atmaz ve null döner', () => {
    const { result } = renderHook(() => usePhotoUrl('u1', null))
    expect(result.current).toBeNull()
    expect(get).not.toHaveBeenCalled()
  })

  it('fotoğrafı yetkili istekle çekip nesne URL\'si verir; aynı fotoğrafı bir kez çeker', async () => {
    get.mockResolvedValue({ data: new Blob(['x']) })
    const a = renderHook(() => usePhotoUrl('u1', 'f1'))
    await waitFor(() => expect(a.result.current).toBe('blob:foto'))
    const b = renderHook(() => usePhotoUrl('u1', 'f1'))
    await waitFor(() => expect(b.result.current).toBe('blob:foto'))
    expect(get).toHaveBeenCalledTimes(1)
    expect(get).toHaveBeenCalledWith('/users/u1/photo', { responseType: 'blob' })
  })

  it('istek başarısız olursa null döner (baş harflere düşülür) ve sonraki denemede yeniden dener', async () => {
    get.mockRejectedValueOnce(new Error('404'))
    const a = renderHook(() => usePhotoUrl('u2', 'f2'))
    await waitFor(() => expect(get).toHaveBeenCalledTimes(1))
    expect(a.result.current).toBeNull()
    get.mockResolvedValue({ data: new Blob(['x']) })
    const b = renderHook(() => usePhotoUrl('u2', 'f2'))
    await waitFor(() => expect(b.result.current).toBe('blob:foto'))
  })
})
