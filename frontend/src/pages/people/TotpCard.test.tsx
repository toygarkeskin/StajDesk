import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api'
import { AppCodeStep } from '../auth/AppCodeStep'
import { TotpCard } from './TotpCard'

const m = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn() }))
vi.mock('@/lib/api', async (load) => {
  const real = await load<typeof import('@/lib/api')>()
  return { ...real, api: { ...real.api, get: m.get, post: m.post } }
})
const show = (el: ReactNode) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{el}</QueryClientProvider>)
const challenge = { challengeId: 'c1', maskedEmail: 'a***@x', expiresAt: '2027-01-01T00:00:00Z', resendAfterSeconds: 0, codeLength: 6, usesApp: true }

beforeEach(() => { vi.clearAllMocks(); m.get.mockResolvedValue({ enabled: false, recoveryCodesLeft: 0 }) })

describe('TotpCard', () => {
  it('parola → karekod → kod → yedek kodlar sırasıyla açar', async () => {
    m.post.mockImplementation(async (url: string) => (url === '/totp/setup' ? { secret: 'ABCDEFGH', uri: 'otpauth://totp/x?secret=ABCDEFGH' } : { codes: ['AAAA-BBBB-CCCC-DDDD'] }))
    show(<TotpCard />)
    fireEvent.click(await screen.findByRole('button', { name: /Kurulumu başlat/ }))
    fireEvent.change(screen.getByLabelText('Mevcut parolanız'), { target: { value: 'parola' } })
    fireEvent.click(screen.getByRole('button', { name: 'Devam et' }))
    expect(await screen.findByTestId('totp-secret')).toHaveTextContent('ABCD EFGH')
    fireEvent.change(screen.getByLabelText(/6 haneli kod/), { target: { value: '12a3456' } })
    fireEvent.click(screen.getByRole('button', { name: /Doğrula ve aç/ }))
    expect(await screen.findByText('AAAA-BBBB-CCCC-DDDD')).toBeInTheDocument()
    expect(m.post).toHaveBeenCalledWith('/totp/confirm', { code: '123456' })
  })

  it('yanlış parolada nedeni alanın altında yazar', async () => {
    m.post.mockRejectedValue(new ApiError('Doğrulama hatası', 400, null, { currentPassword: ['Mevcut parolanız hatalıdır.'] }))
    show(<TotpCard />)
    fireEvent.click(await screen.findByRole('button', { name: /Kurulumu başlat/ }))
    fireEvent.change(screen.getByLabelText('Mevcut parolanız'), { target: { value: 'x' } })
    fireEvent.click(screen.getByRole('button', { name: 'Devam et' }))
    expect(await screen.findByText('Mevcut parolanız hatalıdır.')).toBeInTheDocument()
  })
})

describe('AppCodeStep', () => {
  it('6 hane dolunca kodu gönderir', async () => {
    const ok = vi.fn()
    m.post.mockResolvedValue({ accessToken: 't' })
    show(<AppCodeStep challenge={challenge} onBack={() => {}} onSuccess={ok} />)
    fireEvent.change(screen.getByLabelText('1. hane'), { target: { value: '123456' } })
    await waitFor(() => expect(ok).toHaveBeenCalled())
    expect(m.post).toHaveBeenCalledWith('/auth/login/verify', { challengeId: 'c1', code: '123456' })
  })

  it('yedek kodla girilebilir; kilitlenince yeniden giriş ister', async () => {
    m.post.mockRejectedValue(new ApiError('Çok fazla hatalı deneme yapıldı.', 429, 'TOO_MANY_ATTEMPTS'))
    show(<AppCodeStep challenge={challenge} onBack={() => {}} onSuccess={() => {}} />)
    fireEvent.click(screen.getByRole('button', { name: 'Telefonum yanımda değil' }))
    fireEvent.change(screen.getByLabelText('Yedek kod'), { target: { value: 'AAAA-BBBB-CCCC-DDDD' } })
    fireEvent.click(screen.getByRole('button', { name: /Doğrula ve giriş yap/ }))
    expect(await screen.findByRole('button', { name: /Yeniden giriş yap/ })).toBeInTheDocument()
  })
})
