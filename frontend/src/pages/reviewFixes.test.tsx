import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter, Link, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ErrorBoundary } from '@/components/ErrorBoundary'
import { LimitNote } from '@/components/ui'
import type { License, Survey } from '@/lib/types'
import { useAuth } from '@/store/auth'
import Messages from './comms/Messages'
import { SurveyBuilder } from './comms/Surveys'
import { LicenseDrawer } from './inventory/LicenseDrawer'
import Tickets from './tickets/Tickets'
import Stores from './work/Stores'

/** 26 Aralık 2026 incelemesindeki ekran hatalarının tekrarını önler. */
const m = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn(), put: vi.fn(), download: vi.fn(), send: vi.fn() }))
vi.mock('@/lib/api', async (load) => {
  const real = await load<typeof import('@/lib/api')>()
  return { ...real, api: { ...real.api, get: m.get, post: m.post, put: m.put, download: m.download } }
})
vi.mock('@/lib/e2ee/useE2ee', () => ({
  e2eeSupported: () => true,
  useE2ee: () => ({ data: { send: m.send, sync: async () => ({ messages: [] }), receipt: async () => 0, preview: async () => null }, isError: false }),
}))
vi.mock('@/lib/e2ee/engine', () => ({ E2eeEngine: class {} }))
vi.mock('@/lib/realtime', () => ({ usePollInterval: () => false }))
vi.mock('@/components/confirm', () => ({ useConfirm: () => async () => true }))

const show = (el: ReactNode, path = '/') => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}><MemoryRouter initialEntries={[path]}>{el}</MemoryRouter></QueryClientProvider>,
)
const paged = { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 }

beforeEach(() => {
  vi.clearAllMocks()
  Element.prototype.scrollTo = () => {}
  m.get.mockImplementation(async (url: string) => (url === '/stores' || url === '/tickets' ? paged : []))
  for (const f of [m.post, m.put, m.download, m.send]) f.mockResolvedValue({})
  useAuth.setState({ user: { id: 'ben', permissions: ['stores.manage', 'tickets.manage', 'tickets.view_all'], roles: [] } as never })
})

describe('ErrorBoundary', () => {
  it('çöken ekranda boş sayfa yerine yenileme düğmesi gösterir, başka sayfaya geçince düzelir', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {})
    const Broken = () => { throw new Error('bozuk') }
    show(<><Link to="/saglam">git</Link><ErrorBoundary><Routes><Route path="/" element={<Broken />} /><Route path="/saglam" element={<p>çalışıyor</p>} /></Routes></ErrorBoundary></>)
    expect(screen.getByRole('button', { name: /Sayfayı yenile/ })).toBeInTheDocument()
    fireEvent.click(screen.getByText('git'))
    expect(screen.getByText('çalışıyor')).toBeInTheDocument()
    vi.restoreAllMocks()
  })
})

describe('LimitNote', () => {
  it('yalnızca kayıtların tamamı görünmüyorsa uyarır', () => {
    const { rerender } = render(<LimitNote shown={120} total={300} hint="Süzgeç kullanın." />)
    expect(screen.getByText(/300 kaydın 120 tanesi/)).toBeInTheDocument()
    rerender(<LimitNote shown={120} total={120} hint="Süzgeç kullanın." />)
    expect(screen.queryByText(/kaydın/)).toBeNull()
  })
})

describe('Mesajlar', () => {
  it('yarım kalan metin başka sohbete taşınmaz, geri dönünce durur ve doğru kişiye gider', async () => {
    show(<><Link to="/?u=ali">ali</Link><Link to="/?u=veli">veli</Link><Messages /></>, '/?u=ali')
    const box = () => screen.getByLabelText<HTMLInputElement>('Mesaj')
    fireEvent.change(box(), { target: { value: 'Ali için' } })
    fireEvent.click(screen.getByText('veli'))
    expect(box().value).toBe('')
    fireEvent.click(screen.getByText('ali'))
    expect(box().value).toBe('Ali için')
    fireEvent.click(screen.getByLabelText('Gönder'))
    await waitFor(() => expect(m.send).toHaveBeenCalledWith('ali', 'Ali için'))
    await waitFor(() => expect(box().value).toBe(''))
  })
})

describe('Talep CSV', () => {
  it('ekrandaki sekme, arama ve süzgeçleri gönderir; sayfayı göndermez', async () => {
    show(<Tickets />, '/?scope=overdue&q=kasa&priority=Critical&groupId=3&page=2')
    fireEvent.click(screen.getByRole('button', { name: /CSV/ }))
    await waitFor(() => expect(m.download).toHaveBeenCalled())
    const sent = Object.fromEntries(new URL(m.download.mock.calls[0][0], 'http://x').searchParams)
    expect(sent).toEqual({ scope: 'overdue', search: 'kasa', priority: 'Critical', groupId: '3', sort: 'newest' })
  })
})

describe('Mağaza ekleme', () => {
  it('kod ve ad girilince yeni mağaza gönderir', async () => {
    show(<Stores />)
    fireEvent.click(screen.getByRole('button', { name: /Mağaza ekle/ }))
    expect(screen.getByRole('button', { name: /Kaydet/ })).toBeDisabled()
    fireEvent.change(screen.getByLabelText(/^Kod/), { target: { value: 'M001' } })
    fireEvent.change(screen.getByLabelText(/^Mağaza adı(?! veya)/), { target: { value: 'Isparta' } })
    fireEvent.click(screen.getByRole('button', { name: /Kaydet/ }))
    await waitFor(() => expect(m.post).toHaveBeenCalledWith('/stores', expect.objectContaining({ code: 'M001', name: 'Isparta', departmentId: null, managerId: null })))
  })
})

describe('Lisans', () => {
  it('düzenlemede kayıtlı değerleri gösterir ve boş alanları null gönderir', async () => {
    const license: License = { id: 7, name: 'Office', seats: 10, used: 4, isExpired: false }
    show(<LicenseDrawer license={license} onClose={() => {}} />)
    fireEvent.change(screen.getByLabelText(/Lisans adedi/), { target: { value: '12' } })
    fireEvent.click(screen.getByRole('button', { name: /Kaydet/ }))
    await waitFor(() => expect(m.put).toHaveBeenCalledWith('/licenses/7', expect.objectContaining({ name: 'Office', seats: 12, expiresAt: null, cost: null })))
  })
})

describe('Anket düzenleme', () => {
  it('yanıt gelmiş ankette soruları kilitler ama anketi kapatmaya izin verir', async () => {
    const survey: Survey = {
      id: 5, title: 'Yemekhane', isAnonymous: true, isActive: true, isPublished: true, hasResponded: false, canManage: true, responseCount: 3,
      questions: [{ id: 'q1', text: 'Memnun musunuz?', type: 'text', options: [], required: true }],
    }
    show(<SurveyBuilder survey={survey} open onClose={() => {}} />)
    expect(screen.getByDisplayValue('Memnun musunuz?')).toBeDisabled()
    expect(screen.getAllByRole('switch')[0]).toBeDisabled()
    fireEvent.click(screen.getAllByRole('switch')[1])
    fireEvent.click(screen.getByRole('button', { name: /Kaydet/ }))
    await waitFor(() => expect(m.put).toHaveBeenCalledWith('/surveys/5', expect.objectContaining({ isActive: false, isAnonymous: true })))
  })
})
