import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api'
import { PasswordForm } from '../auth/SetPassword'
import { PasskeyCard } from './PasskeyCard'

const m = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn(), register: vi.fn() }))
vi.mock('@/lib/api', async (load) => {
  const real = await load<typeof import('@/lib/api')>()
  return { ...real, api: { ...real.api, get: m.get, post: m.post } }
})
vi.mock('@/lib/passkey', async (load) => ({ ...(await load<typeof import('@/lib/passkey')>()), passkeySupported: () => true, registerPasskey: m.register }))
const show = (el: ReactNode) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{el}</QueryClientProvider>)
const type = (label: string | RegExp, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } })

beforeEach(() => { vi.clearAllMocks(); m.get.mockResolvedValue([]) })

describe('PasskeyCard', () => {
  it('parola yazılmadan eklenemez; parola sunucuya gider', async () => {
    m.register.mockResolvedValue({})
    show(<PasskeyCard />)
    const add = screen.getByRole('button', { name: 'Passkey ekle' })
    expect(add).toBeDisabled()
    type('Passkey adı', 'Telefonum')
    type(/mevcut parolanız/, 'parola')
    fireEvent.click(add)
    await waitFor(() => expect(m.register).toHaveBeenCalledWith('Telefonum', 'parola'))
    await waitFor(() => expect(screen.getByLabelText(/mevcut parolanız/)).toHaveValue(''))
  })

  it('yanlış parolada nedeni alanın altında yazar', async () => {
    m.register.mockRejectedValue(new ApiError('Doğrulama hatası', 400, null, { currentPassword: ['Mevcut parolanız hatalıdır.'] }))
    show(<PasskeyCard />)
    type(/mevcut parolanız/, 'x')
    fireEvent.click(screen.getByRole('button', { name: 'Passkey ekle' }))
    expect(await screen.findByText('Mevcut parolanız hatalıdır.')).toBeInTheDocument()
  })
})

describe('PasswordForm', () => {
  const fill = () => { type('Mevcut / geçici parola', 'Eski-Parola-1'); type('Yeni parola', 'Yeni-Parola-2'); type('Yeni parola (tekrar)', 'Yeni-Parola-2') }

  it("kayıtlı passkey varsa silmeyi sorar ve seçimi gönderir", async () => {
    m.get.mockResolvedValue([{ id: '1' }, { id: '2' }])
    m.post.mockRejectedValue(new ApiError('dur', 400))
    show(<PasswordForm offerPasskeyRemoval />)
    fireEvent.click(await screen.findByRole('checkbox', { name: /Kayıtlı 2 passkey/ }))
    fill()
    fireEvent.click(screen.getByRole('button', { name: /Parolayı kaydet/ }))
    await waitFor(() => expect(m.post).toHaveBeenCalledWith('/auth/change-password', { currentPassword: 'Eski-Parola-1', newPassword: 'Yeni-Parola-2', removePasskeys: true }))
  })

  it('ilk girişteki zorunlu parola değişiminde sorulmaz', () => {
    show(<PasswordForm />)
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
    expect(m.get).not.toHaveBeenCalled()
  })
})
