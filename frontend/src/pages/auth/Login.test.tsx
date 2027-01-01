import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { DemoNotice } from '@/components/layout'
import { api } from '@/lib/api'
import type { AuthResponse, Me } from '@/lib/types'
import { useAuth } from '@/store/auth'
import Login from './Login'

const visitor = { id: 'u1', fullName: 'Ahmet Yılmaz', roles: [], permissions: [], mustChangePassword: false, isDemo: true } as unknown as Me
const status = (demoLogin: boolean) => vi.spyOn(api, 'get').mockResolvedValue({ enabled: false, demoAccounts: !demoLogin, demoLogin })
const page = () => render(<MemoryRouter><Login /></MemoryRouter>)

beforeEach(() => act(() => useAuth.getState().clear()))
afterEach(() => { vi.restoreAllMocks(); act(() => useAuth.getState().clear()) })

describe('demo girişi', () => {
  it('kapalıyken düğme görünmez', async () => {
    status(false)
    page()
    expect(await screen.findByText('Demo hesapları')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Demo olarak gez' })).toBeNull()
  })

  it('açıkken parolasız oturum açar ve örnek hesap listesini gizler', async () => {
    status(true)
    const post = vi.spyOn(api, 'post').mockResolvedValue({ accessToken: 't', expiresAt: '', user: visitor } satisfies AuthResponse)
    page()
    const button = await screen.findByRole('button', { name: 'Demo olarak gez' })
    expect(screen.queryByText('Demo hesapları')).toBeNull()
    fireEvent.click(button)
    await waitFor(() => expect(useAuth.getState().user?.isDemo).toBe(true))
    expect(post).toHaveBeenCalledWith('/auth/demo')
  })
})

describe('DemoNotice', () => {
  const signIn = (user: Me) => act(() => useAuth.getState().setSession({ accessToken: 't', expiresAt: '', user }))

  it('yalnızca demo oturumunda görünür', () => {
    signIn({ ...visitor, isDemo: false })
    const { unmount } = render(<DemoNotice />)
    expect(screen.queryByRole('note')).toBeNull()
    unmount()
    signIn(visitor)
    render(<DemoNotice />)
    expect(screen.getByRole('note')).toHaveTextContent('değişiklik kapalı')
  })
})