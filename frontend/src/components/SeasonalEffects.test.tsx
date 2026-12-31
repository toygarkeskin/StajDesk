import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, afterEach, describe, expect, it, vi } from 'vitest'
import { newYearOf } from '@/lib/seasonal'
import { SeasonalPanel } from '@/pages/admin/SeasonalPanel'
import { SeasonalEffects } from './SeasonalEffects'

const m = vi.hoisted(() => ({ get: vi.fn(), put: vi.fn() }))
vi.mock('@/lib/api', async (load) => {
  const real = await load<typeof import('@/lib/api')>()
  return { ...real, api: { ...real.api, get: m.get, put: m.put } }
})

const show = (el: ReactNode) => render(<QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>{el}</QueryClientProvider>)
const root = document.documentElement
const reduceMotion = (matches: boolean) => vi.stubGlobal('matchMedia', () => ({ matches }))

beforeEach(() => {
  vi.clearAllMocks()
  HTMLCanvasElement.prototype.getContext = (() => null) as never // jsdom çizim yapamaz
  reduceMotion(false)
})
afterEach(() => vi.unstubAllGlobals())

describe('SeasonalEffects', () => {
  it('açıkken kar ve ışıkları gösterir, ekrandan kalkınca sınıfı temizler', async () => {
    m.get.mockResolvedValue({ active: 'new-year' })
    const { unmount } = show(<SeasonalEffects />)
    expect(await screen.findByTestId('snow')).toHaveAttribute('aria-hidden')
    expect(screen.getByTestId('lights')).toBeInTheDocument()
    expect(root).toHaveClass('new-year')
    unmount()
    expect(root).not.toHaveClass('new-year')
  })

  it.each([['kapalıyken', () => Promise.resolve({ active: null })], ['sunucuya ulaşılamazsa', () => Promise.reject(new Error('ağ'))]])('%s hiçbir şey değişmez', async (_ad, yanit) => {
    m.get.mockImplementation(yanit)
    const { container } = show(<SeasonalEffects />)
    await waitFor(() => expect(m.get).toHaveBeenCalledWith('/public/theme'))
    await Promise.resolve()
    expect(container).toBeEmptyDOMElement()
    expect(root).not.toHaveClass('new-year')
  })

  it('azaltılmış hareket isteyen kullanıcıya kar yağmaz', async () => {
    reduceMotion(true)
    m.get.mockResolvedValue({ active: 'new-year' })
    show(<SeasonalEffects />)
    await screen.findByTestId('lights')
    expect(screen.queryByTestId('snow')).toBeNull()
  })
})

describe('Yılbaşı görünümü ayarı', () => {
  it('tek tıkla süresiz açılır ve tekrar tıklayınca kapanır', async () => {
    m.get.mockResolvedValue({ isActive: false, endsAt: null, isLive: false })
    m.put.mockImplementation(async (_u, b) => ({ ...b, isLive: b.isActive }))
    show(<SeasonalPanel />)
    fireEvent.click(await screen.findByRole('switch'))
    expect(await screen.findByText(/Siz kapatana kadar açık kalır/)).toBeInTheDocument()
    expect(m.put).toHaveBeenLastCalledWith('/seasonal-theme', { isActive: true, endsAt: null })
    fireEvent.click(screen.getByRole('switch'))
    expect(await screen.findByText('Kapalı')).toBeInTheDocument()
    expect(m.put).toHaveBeenLastCalledWith('/seasonal-theme', { isActive: false, endsAt: null })
  })

  it('geçen yıldan kalan bitiş tarihi yeniden açmayı engellemez', async () => {
    m.get.mockResolvedValue({ isActive: true, endsAt: '2020-01-05T00:00:00Z', isLive: false })
    m.put.mockResolvedValue({ isActive: true, endsAt: null, isLive: true })
    show(<SeasonalPanel />)
    const anahtar = await screen.findByRole('switch')
    expect(anahtar).toHaveAttribute('aria-checked', 'false')
    fireEvent.click(anahtar)
    await waitFor(() => expect(m.put).toHaveBeenCalledWith('/seasonal-theme', { isActive: true, endsAt: null }))
  })
})

it('kutlanan yıl aralıkta gelecek yıl, ocakta içinde bulunulan yıldır', () => {
  expect(newYearOf(new Date(2026, 11, 30))).toBe(2027)
  expect(newYearOf(new Date(2027, 0, 3))).toBe(2027)
})
