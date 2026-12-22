import axios, { AxiosError, type AxiosResponse } from 'axios'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { http, refreshSession } from './api'
import type { AuthResponse } from './types'
import { useAuth } from '@/store/auth'

const session = { accessToken: 'eski', user: { id: 'u1' } } as unknown as AuthResponse
const failure = (status: number, code?: string) =>
  new AxiosError('x', undefined, undefined, undefined, status ? ({ status, data: { code } } as AxiosResponse) : undefined)

describe('refreshSession', () => {
  beforeEach(async () => {
    vi.restoreAllMocks()
    await new Promise((r) => setTimeout(r, 5)) // önceki yenilemenin kilidi kalksın
    useAuth.getState().setSession(session)
  })

  it.each([[0], [429], [500], [503]])('geçici hatada (%i) oturumu kapatmaz', async (status) => {
    vi.spyOn(axios, 'post').mockRejectedValue(failure(status))
    expect(await refreshSession()).toBeNull()
    expect(useAuth.getState().user?.id).toBe('u1')
  })

  it.each([[401], [403]])('sunucu reddedince (%i) oturumu kapatır', async (status) => {
    vi.spyOn(axios, 'post').mockRejectedValue(failure(status))
    expect(await refreshSession()).toBeNull()
    expect(useAuth.getState().user).toBeNull()
  })

  it('başka sekme yenilerken oturumu kapatmaz', async () => {
    const post = vi.spyOn(axios, 'post').mockRejectedValue(failure(401, 'REFRESH_IN_PROGRESS'))
    expect(await refreshSession()).toBeNull()
    expect(post).toHaveBeenCalledTimes(2)
    expect(useAuth.getState().user?.id).toBe('u1')
  })

  it('kesinti sürerken istek anlaşılır hata verir, sonra kendiliğinden düzelir', async () => {
    const post = vi.spyOn(axios, 'post').mockRejectedValueOnce(failure(0))
    const adapter = vi.fn(async (config) => {
      if (config.headers.Authorization === 'Bearer yeni') return { status: 200, data: {}, config, headers: {}, statusText: '' }
      throw new AxiosError('x', undefined, config, undefined, { status: 401, data: {} } as AxiosResponse)
    })
    await expect(http.get('/tickets', { adapter })).rejects.toThrow('Sunucuya şu anda ulaşılamıyor')
    await new Promise((r) => setTimeout(r, 5))
    post.mockResolvedValueOnce({ status: 200, data: { data: { ...session, accessToken: 'yeni' } } })
    expect((await http.get('/tickets', { adapter })).status).toBe(200)
  })
})
