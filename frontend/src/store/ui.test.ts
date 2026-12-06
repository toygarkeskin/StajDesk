import { beforeEach, describe, expect, it, vi } from 'vitest'

/** Menü ve tema tercihi tarayıcıda saklanır; mağaza modül yüklenirken okuduğu için her senaryoda modül sıfırlanır. */
describe('useUi: kenar çubuğu tercihi', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.resetModules()
    vi.restoreAllMocks()
  })

  it('varsayılan olarak açıktır', async () => {
    const { useUi } = await import('./ui')
    expect(useUi.getState().sidebarCollapsed).toBe(false)
  })

  it('daraltma tercihi yazılır ve uygulama yeniden açıldığında korunur', async () => {
    const first = await import('./ui')
    first.useUi.getState().toggleSidebar()
    expect(first.useUi.getState().sidebarCollapsed).toBe(true)
    expect(localStorage.getItem('stajdesk-sidebar')).toBe('1')

    vi.resetModules() // "uygulama yeniden açıldı"
    const reopened = await import('./ui')
    expect(reopened.useUi.getState().sidebarCollapsed).toBe(true)

    reopened.useUi.getState().toggleSidebar()
    expect(localStorage.getItem('stajdesk-sidebar')).toBe('0')
    vi.resetModules()
    expect((await import('./ui')).useUi.getState().sidebarCollapsed).toBe(false)
  })

  it('tarayıcı depolaması kapalıysa (gizli mod) hata vermez, tercih oturum boyunca çalışır', async () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => { throw new Error('erişim yok') })
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => { throw new Error('erişim yok') })
    const { useUi } = await import('./ui')
    expect(useUi.getState().sidebarCollapsed).toBe(false)
    expect(() => useUi.getState().toggleSidebar()).not.toThrow()
    expect(useUi.getState().sidebarCollapsed).toBe(true)
  })

  it('mobil menü durumu kalıcı değildir', async () => {
    const { useUi } = await import('./ui')
    useUi.getState().setMobileNav(true)
    expect(useUi.getState().mobileNav).toBe(true)
    vi.resetModules()
    expect((await import('./ui')).useUi.getState().mobileNav).toBe(false)
  })
})
