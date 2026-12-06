import { act, render, renderHook, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { _resetUnsaved, useUnsavedChanges } from '@/lib/unsaved'
import { ATTEMPT_KEY, DISMISSED_KEY, navigation } from '@/lib/updateCheck'
import { APP_VERSION } from '@/lib/version'
import { ConfirmCtx } from './confirm'
import { UpdateBanner } from './UpdateBanner'

const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn() }))
vi.mock('sonner', () => ({ toast }))

const TEXT = 'Sistem güncellendi! Güncellemek ister misiniz?'
const publish = (version: string) => vi.stubGlobal('fetch', vi.fn(async () => ({ ok: true, json: async () => ({ version }) })))

function mount(confirm = vi.fn(async () => '' as string | false)) {
  const view = render(<ConfirmCtx.Provider value={confirm}><UpdateBanner /></ConfirmCtx.Provider>)
  return { confirm, ...view }
}

beforeEach(() => {
  localStorage.clear()
  sessionStorage.clear()
  _resetUnsaved()
  vi.stubGlobal('ResizeObserver', class { observe() {} disconnect() {} unobserve() {} })
  vi.spyOn(navigation, 'reload').mockImplementation(() => {})
  vi.spyOn(navigation, 'replace').mockImplementation(() => {})
  toast.success.mockClear()
  toast.error.mockClear()
})
afterEach(() => { vi.unstubAllGlobals(); vi.restoreAllMocks() })

describe('UpdateBanner (ek §7 senaryoları)', () => {
  it('1. çalışan sürüm güncelse bildirim görünmez', async () => {
    publish(APP_VERSION)
    mount()
    await waitFor(() => expect(fetch).toHaveBeenCalled())
    expect(screen.queryByText(TEXT)).toBeNull()
  })

  it('2. daha yeni sürümde tam metin ve Evet / Hayır görünür', async () => {
    publish('99.0.0')
    mount()
    expect(await screen.findByText(TEXT)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Evet' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Hayır' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent(TEXT) // ekran okuyucuya bildirilir
  })

  it('4+5. Hayır bildirimi kapatır, aynı sürümde tekrar çıkmaz, daha yeni sürümde yeniden çıkar', async () => {
    publish('99.0.0')
    const first = mount()
    await userEvent.click(await screen.findByRole('button', { name: 'Hayır' }))
    expect(screen.queryByText(TEXT)).toBeNull()
    expect(localStorage.getItem(DISMISSED_KEY)).toBe('99.0.0')
    expect(navigation.reload).not.toHaveBeenCalled() // arka planda güncelleme başlamaz
    first.unmount()

    mount() // sayfa geçişi / yeni sekme: aynı sürüm için yine görünmez
    await waitFor(() => expect(fetch).toHaveBeenCalledTimes(2))
    expect(screen.queryByText(TEXT)).toBeNull()

    publish('99.1.0') // yeni sürüm yayımlandı
    mount()
    expect(await screen.findByText(TEXT)).toBeInTheDocument()
  })

  it('3. Evet: kaydedilmemiş veri yoksa doğrudan yeniler ve denemeyi kaydeder', async () => {
    publish('99.0.0')
    const { confirm } = mount()
    await userEvent.click(await screen.findByRole('button', { name: 'Evet' }))
    expect(confirm).not.toHaveBeenCalled()
    expect(navigation.reload).toHaveBeenCalledTimes(1)
    expect(JSON.parse(sessionStorage.getItem(ATTEMPT_KEY)!)).toEqual({ version: '99.0.0', count: 1 })
  })

  it('3. Evet: kaydedilmemiş veri varsa önce onay ister; vazgeçilirse yenilemez, onaylanırsa yeniler', async () => {
    renderHook(() => useUnsavedChanges(true))
    publish('99.0.0')
    const confirm = vi.fn<() => Promise<string | false>>().mockResolvedValueOnce(false).mockResolvedValueOnce('')
    mount(confirm)
    const yes = await screen.findByRole('button', { name: 'Evet' })

    await userEvent.click(yes)
    expect(confirm).toHaveBeenCalledTimes(1)
    expect(navigation.reload).not.toHaveBeenCalled()
    expect(screen.getByText(TEXT)).toBeInTheDocument() // oturum ve ekran olduğu gibi kalır

    await userEvent.click(yes)
    expect(navigation.reload).toHaveBeenCalledTimes(1)
  })

  it('6. iki denemeden sonra yenileme başarısızsa döngüye girmez: hata bildirir ve o sürümü susturur', async () => {
    sessionStorage.setItem(ATTEMPT_KEY, JSON.stringify({ version: '99.0.0', count: 2 }))
    publish('99.0.0')
    mount()
    await waitFor(() => expect(toast.error).toHaveBeenCalledTimes(1))
    expect(screen.queryByText(TEXT)).toBeNull()
    expect(localStorage.getItem(DISMISSED_KEY)).toBe('99.0.0')
    expect(sessionStorage.getItem(ATTEMPT_KEY)).toBeNull()
    expect(navigation.reload).not.toHaveBeenCalled()
  })

  it('6. ilk denemeden sonra hâlâ eski sürümse bildirim yeniden sorulur (2. deneme önbellek aşar)', async () => {
    sessionStorage.setItem(ATTEMPT_KEY, JSON.stringify({ version: '99.0.0', count: 1 }))
    publish('99.0.0')
    mount()
    await userEvent.click(await screen.findByRole('button', { name: 'Evet' }))
    expect(navigation.reload).not.toHaveBeenCalled()
    expect(navigation.replace).toHaveBeenCalledTimes(1)
    expect(navigation.replace).toHaveBeenCalledWith(expect.stringContaining('_v=99.0.0'))
  })

  it('yenilemeden sonra yeni sürüm yüklendiyse başarı bildirir ve deneme kaydını siler', async () => {
    sessionStorage.setItem(ATTEMPT_KEY, JSON.stringify({ version: APP_VERSION, count: 1 }))
    publish(APP_VERSION)
    mount()
    await waitFor(() => expect(toast.success).toHaveBeenCalledWith(expect.stringContaining(APP_VERSION)))
    expect(sessionStorage.getItem(ATTEMPT_KEY)).toBeNull()
  })

  it('6. ağ hatası, bozuk yanıt ve çevrimdışı durum uygulamayı bozmaz', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => { throw new Error('offline') }))
    mount()
    await waitFor(() => expect(fetch).toHaveBeenCalled())
    expect(screen.queryByText(TEXT)).toBeNull()
    expect(toast.error).not.toHaveBeenCalled()
  })

  it('6. başka sekmede "Hayır" denirse bu sekmedeki bildirim de kapanır', async () => {
    publish('99.0.0')
    mount()
    expect(await screen.findByText(TEXT)).toBeInTheDocument()
    act(() => { window.dispatchEvent(new StorageEvent('storage', { key: DISMISSED_KEY, newValue: '99.0.0' })) })
    await waitFor(() => expect(screen.queryByText(TEXT)).toBeNull())
  })
})
