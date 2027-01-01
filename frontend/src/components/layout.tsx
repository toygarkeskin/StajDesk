import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Activity, Bell, BellRing, Blocks, BriefcaseBusiness, CalendarRange, ChartPie, ChartSpline, CheckCheck, ChevronRight, Contact, DatabaseZap, Files, Fingerprint,
  Headset, History, LayoutDashboard, Library, LogOut, MapPinned, Medal, Menu, MessageCircle, Milestone, MonitorSmartphone, Moon, Network, Newspaper,
  PanelLeftClose, PanelLeftOpen, PanelsTopLeft, PencilRuler, Plus, Route, ScrollText, Search, Send, ShieldCheck, Siren, SquareKanban, Stamp, Sun, Ticket,
  TreePalm, UserRoundCog, UserRoundPlus, X,
} from 'lucide-react'
import { useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api } from '@/lib/api'
import { fmt, roleLabel } from '@/lib/format'
import { DynamicIcon } from '@/lib/icon'
import { forgetLocalDevice, hasLocalDevice } from '@/lib/e2ee/logout'
import { showRealtimeToast, usePollInterval, useRealtime, type RealtimeNotification } from '@/lib/realtime'
import type { AppEntry, DirectoryEntry, NotificationItem, Paged } from '@/lib/types'
import { useDebounced } from '@/lib/useDebounced'
import { cn } from '@/lib/utils'
import { useAuth, useCan } from '@/store/auth'
import { APP_VERSION, withV } from '@/lib/version'
import { useUi } from '@/store/ui'
import { UpdateBanner } from './UpdateBanner'
import { Avatar, Modal, Spinner } from './ui'
import { useEscape } from './useEscape'

/** StajDesk sembolü: kaydırılmış iki çalışma yüzeyi (S) ve canlı durum noktası. */
export function BrandMark({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 32 32" className={cn('h-9 w-9 shrink-0', className)} aria-hidden>
      <path d="M11 1h11a9 9 0 0 1 9 9v12a9 9 0 0 1-9 9H3a2 2 0 0 1-2-2V11A10 10 0 0 1 11 1Z" fill="#17243b" stroke="#ffffff" strokeOpacity=".14" />
      <path d="M11 8.5h8a2.75 2.75 0 0 1 0 5.5h-8a2.75 2.75 0 0 1 0-5.5Z" fill="#898bff" />
      <path d="M13 18h8a2.75 2.75 0 0 1 0 5.5h-8a2.75 2.75 0 0 1 0-5.5Z" fill="#53d9bd" />
      <path d="M8.25 11.25 23.75 20.75" stroke="#898bff" strokeOpacity=".45" strokeWidth="2.5" strokeLinecap="round" />
      <circle cx="24.75" cy="10" r="2.5" fill="#ffb45b" />
    </svg>
  )
}

export function Logo({ compact, light }: { compact?: boolean; light?: boolean }) {
  return (
    <span className="inline-flex items-center gap-2.5">
      <span className="brand-mark"><BrandMark /></span>
      {!compact && (
        <span className="leading-none">
          <span className={cn('block font-display text-[19px] font-bold tracking-tight', light ? 'text-white' : 'text-fg')}>Staj<span className={light ? 'text-[#898bff]' : 'text-primary'}>Desk</span></span>
          <span className={cn('mt-0.5 block text-[10px] font-semibold tracking-[0.16em] uppercase', light ? 'text-white/55' : 'text-muted')}>by Devoplus</span>
        </span>
      )}
    </span>
  )
}

type NavItem = { to: string; label: string; icon: React.ComponentType<{ className?: string }>; perms?: string[]; badge?: 'approvals' | 'messages' | 'notifications'; end?: boolean }
type NavGroup = { title: string; items: NavItem[] }

const NAV: NavGroup[] = [
  { title: 'Genel', items: [
    { to: '/', label: 'Ana Sayfa', icon: LayoutDashboard, end: true },
    { to: '/notifications', label: 'Bildirim Merkezi', icon: BellRing, badge: 'notifications' },
    { to: '/messages', label: 'Mesajlar', icon: MessageCircle, badge: 'messages' },
  ] },
  { title: 'Destek', items: [
    { to: '/tickets', label: 'Talepler', icon: Ticket },
    { to: '/kb', label: 'Bilgi Bankası & SSS', icon: Library },
    { to: '/inventory', label: 'Envanter', icon: MonitorSmartphone },
  ] },
  { title: 'İş Akışları', items: [
    { to: '/apps', label: 'Uygulama Merkezi', icon: Blocks },
    { to: '/requests', label: 'Başvurularım', icon: Send },
    { to: '/approvals', label: 'Onaylarım', icon: Stamp, badge: 'approvals' },
    { to: '/tasks', label: 'Görevler', icon: SquareKanban },
    { to: '/projects', label: 'Projeler', icon: Milestone },
  ] },
  { title: 'Kurum', items: [
    { to: '/announcements', label: 'Duyurular & Haberler', icon: Newspaper },
    { to: '/events', label: 'Etkinlikler', icon: CalendarRange },
    { to: '/directory', label: 'Çalışan Rehberi', icon: Contact },
    { to: '/achievements', label: 'Çalışan Başarıları', icon: Medal },
    { to: '/surveys', label: 'Anketler', icon: ChartPie },
    { to: '/documents', label: 'Dokümanlar', icon: Files },
    { to: '/jobs', label: 'İş İlanları', icon: BriefcaseBusiness },
    { to: '/stores', label: 'Mağazalar', icon: MapPinned },
    { to: '/on-call', label: 'Nöbetçi Kişi', icon: Siren },
  ] },
  { title: 'Analiz', items: [
    { to: '/reports', label: 'Raporlar', icon: ChartSpline, perms: ['reports.view', 'reports.view_department', 'tickets.view_all', 'inventory.view'] },
  ] },
  { title: 'Yönetim', items: [
    { to: '/admin/users', label: 'Kullanıcılar', icon: UserRoundCog, perms: ['users.manage'] },
    { to: '/admin/account-requests', label: 'Hesap Talepleri', icon: UserRoundPlus, perms: ['accounts.request', 'accounts.approve'] },
    { to: '/admin/organization', label: 'Organizasyon', icon: Network, perms: ['org.manage', 'users.manage'] },
    { to: '/admin/groups', label: 'Destek Grupları', icon: Headset, perms: ['org.manage', 'tickets.configure'] },
    { to: '/admin/roles', label: 'Roller & Yetkiler', icon: Fingerprint, perms: ['roles.manage', 'users.manage'] },
    { to: '/admin/helpdesk', label: 'Kategoriler & Kurallar', icon: Route, perms: ['tickets.configure'] },
    { to: '/admin/forms', label: 'Form Tasarımcısı', icon: PencilRuler, perms: ['forms.manage'] },
    { to: '/admin/content', label: 'İçerik & Banner', icon: PanelsTopLeft, perms: ['content.manage'] },
    { to: '/admin/leave', label: 'İzin Bakiyeleri', icon: TreePalm, perms: ['leave.manage'] },
    { to: '/admin/audit', label: 'Denetim Kayıtları', icon: ScrollText, perms: ['audit.view'] },
    { to: '/system', label: 'Sistem Durumu', icon: Activity, end: true, perms: ['system.manage'] },
    { to: '/system/cache', label: 'Önbellek', icon: DatabaseZap, perms: ['system.manage'] },
  ] },
]

function useCounters() {
  const token = useAuth((s) => s.accessToken)
  const poll = usePollInterval(20000)
  const notifications = useQuery({ queryKey: ['notif-count'], queryFn: () => api.get<number>('/notifications/unread-count'), refetchInterval: poll, enabled: !!token })
  const messages = useQuery({ queryKey: ['msg-count'], queryFn: () => api.get<number>('/messages/unread-count'), refetchInterval: poll, enabled: !!token })
  const approvals = useQuery({ queryKey: ['approval-count'], queryFn: () => api.get<Paged<unknown>>('/submissions', { scope: 'approvals', pageSize: 1 }).then((p) => p.totalCount), refetchInterval: poll, enabled: !!token })
  return { notifications: notifications.data ?? 0, messages: messages.data ?? 0, approvals: approvals.data ?? 0 }
}

/** Masaüstü menüsü ve mobil çekmecede aynı gezinme; aktif sayfanın arkasındaki gösterge yeni konuma kayar. */
function NavList({ groups, collapsed, counters, tip, showTip, setTip }: {
  groups: NavGroup[]; collapsed: boolean; counters: ReturnType<typeof useCounters>
  tip: { label: string; top: number } | null; showTip: (e: React.SyntheticEvent<HTMLElement>, label: string) => void; setTip: (t: null) => void
}) {
  const { pathname } = useLocation()
  const list = useRef<HTMLDivElement>(null)
  const [mark, setMark] = useState<{ top: number; height: number } | null>(null)
  useLayoutEffect(() => {
    const el = [...(list.current?.querySelectorAll<HTMLElement>('a[aria-current="page"]') ?? [])].pop()
    setMark(el ? { top: el.offsetTop, height: el.offsetHeight } : null)
  }, [pathname, collapsed, groups.length])
  return (
    <nav id={collapsed ? 'sidebar-nav' : 'sidebar-nav-mobile'} className={cn('min-h-0 flex-1 overflow-y-auto pb-4 scroll-thin', collapsed ? 'px-1.5' : 'px-3')} aria-label="Ana menü" onScroll={() => setTip(null)}>
      <div ref={list} className="relative">
        {mark && (
          <span aria-hidden style={{ transform: `translateY(${mark.top}px)`, height: mark.height }}
            className="pointer-events-none absolute inset-x-0 top-0 rounded-[14px] bg-[#898bff]/22 transition-[transform,height] duration-500 ease-[cubic-bezier(0.3,1.2,0.4,1)]">
            {!collapsed && <span className="absolute top-1/2 right-3 h-1.5 w-1.5 -translate-y-1/2 rounded-full bg-amber shadow-[0_0_10px_2px_rgb(255_180_91/0.6)]" />}
          </span>
        )}
        {groups.map((g) => (
          <div key={g.title} className="mt-4 first:mt-1">
            {!collapsed
              ? <div className="flex items-center gap-2 px-3 pb-1.5 font-display text-[10.5px] font-semibold tracking-[0.18em] text-dock-muted uppercase">{g.title}<span aria-hidden className="h-px flex-1 bg-white/10" /></div>
              : <div aria-hidden className="mx-auto mb-2 h-px w-5 bg-white/15" />}
            <ul className="space-y-0.5">
              {g.items.map((i) => {
                const count = i.badge ? counters[i.badge] : 0
                return (
                  <li key={i.to}>
                    <NavLink to={i.to} end={i.end}
                      aria-label={collapsed ? (count > 0 ? `${i.label} (${count})` : i.label) : undefined}
                      aria-describedby={collapsed && tip?.label === i.label ? 'nav-tip' : undefined}
                      onMouseEnter={collapsed ? (e) => showTip(e, i.label) : undefined}
                      onFocus={collapsed ? (e) => showTip(e, i.label) : undefined}
                      onMouseLeave={collapsed ? () => setTip(null) : undefined}
                      onBlur={collapsed ? () => setTip(null) : undefined}
                      className={({ isActive }) => cn('group relative flex h-10 items-center gap-3 rounded-[14px] px-3 text-[13.5px] font-medium transition-colors focus-visible:outline-2 focus-visible:outline-amber',
                        collapsed && 'justify-center px-0',
                        isActive ? 'font-semibold text-white' : 'text-dock-muted hover:bg-white/6 hover:text-white')}>
                      {({ isActive }) => (
                        <>
                          <i.icon className={cn('h-[19px] w-[19px] shrink-0 transition-transform duration-200 group-hover:scale-110', isActive && 'text-[#b9baff]')} />
                          {!collapsed && <span className="truncate">{i.label}</span>}
                          {count > 0 && (
                            <span className={cn('animate-pop rounded-md bg-amber px-1.5 text-[10px] leading-[17px] font-bold text-[#17243b]', collapsed ? 'absolute -top-0.5 right-0' : 'mr-4 ml-auto')}>{count > 99 ? '99+' : count}</span>
                          )}
                        </>
                      )}
                    </NavLink>
                  </li>
                )
              })}
            </ul>
          </div>
        ))}
      </div>
    </nav>
  )
}

function Sidebar() {
  const { can } = useCan()
  const user = useAuth((s) => s.user)!
  const { sidebarCollapsed: desktopCollapsed, toggleSidebar, mobileNav, setMobileNav } = useUi()
  const counters = useCounters()
  const location = useLocation()
  useEffect(() => setMobileNav(false), [location.pathname, setMobileNav])
  const groups = NAV.map((g) => ({ ...g, items: g.items.filter((i) => !i.perms || can(...i.perms)) })).filter((g) => g.items.length > 0)

  // Mobil çekmece: Escape ile kapanır, açılınca odak içeri girer, Tab çekmece içinde döner, kapanınca odak menü düğmesine döner
  useEscape(() => setMobileNav(false), mobileNav)
  const drawerRef = useRef<HTMLElement>(null)
  useEffect(() => {
    if (!mobileNav) return
    const opener = document.activeElement as HTMLElement | null
    (drawerRef.current?.querySelector<HTMLElement>('[aria-label="Menüyü kapat"]') ?? drawerRef.current?.querySelector<HTMLElement>('button, a[href]'))?.focus()
    return () => opener?.focus?.()
  }, [mobileNav])
  const trapTab = (e: React.KeyboardEvent) => {
    if (e.key !== 'Tab') return
    // Yalnızca görünür öğeler: display:none olan (ör. masaüstüne özel daralt düğmesi) odak alamaz
    const items = [...(drawerRef.current?.querySelectorAll<HTMLElement>('button:not([disabled]), a[href]') ?? [])].filter((el) => el.offsetParent !== null)
    if (items.length === 0) return
    const first = items[0], last = items[items.length - 1]
    if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus() }
    else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus() }
  }

  // Daraltılmış menüde ikonların anlamı: hover ve klavye odağında görünen, ekran okuyucuya da bildirilen ipucu.
  // nav kendi içinde kaydığı için ipucu fixed konumlanır (yoksa kırpılır).
  const [tip, setTip] = useState<{ label: string; top: number } | null>(null)
  const showTip = (e: React.SyntheticEvent<HTMLElement>, label: string) => {
    const r = e.currentTarget.getBoundingClientRect()
    setTip({ label, top: r.top + r.height / 2 })
  }

  /** Mobil çekmece her zaman geniş (etiketli) çizilir; daraltma yalnızca masaüstü menüsüne aittir. */
  const renderNav = (collapsed: boolean) => (
    <div className="flex h-full flex-col">
      <div className={cn('flex h-[68px] shrink-0 items-center gap-2 px-4', collapsed ? 'justify-center px-0' : 'justify-between')}>
        <Link to="/" aria-label="Ana sayfa" className="transition-transform hover:scale-105"><Logo compact={collapsed} light /></Link>
        {!collapsed && <button className="btn h-10 w-10 px-0 text-dock-muted hover:bg-white/10 hover:text-white lg:hidden" onClick={() => setMobileNav(false)} aria-label="Menüyü kapat"><X className="h-4 w-4" /></button>}
      </div>
      <NavList groups={groups} collapsed={collapsed} counters={counters} tip={tip} showTip={showTip} setTip={setTip} />
      <div className={cn('shrink-0 border-t border-white/10 p-2.5', collapsed && 'px-1.5')}>
        <div className={cn('flex items-center gap-1.5', collapsed && 'flex-col')}>
          <Link to="/profile" aria-label="Profil sayfam" className={cn('flex min-w-0 items-center gap-2.5 rounded-[14px] p-1.5 transition-colors hover:bg-white/10', !collapsed && 'flex-1 bg-white/5')}>
            <Avatar name={user.fullName} size={32} userId={user.id} photoId={user.photoFileId} className="!ring-0" />
            {!collapsed && (
              <span className="min-w-0 leading-tight">
                <span className="block truncate text-[12.5px] font-semibold text-white">{user.firstName}</span>
                <span className="block truncate text-[11px] text-dock-muted">{user.jobTitle ?? roleLabel[user.roles[0]?.code]}</span>
              </span>
            )}
          </Link>
          <button className="btn hidden h-10 w-10 shrink-0 px-0 text-dock-muted hover:bg-white/10 hover:text-white lg:inline-flex" onClick={() => { setTip(null); toggleSidebar() }}
            aria-label={collapsed ? 'Menüyü genişlet' : 'Menüyü daralt'} aria-expanded={!collapsed} aria-controls="sidebar-nav"
            onMouseEnter={collapsed ? (e) => showTip(e, 'Menüyü genişlet') : undefined} onFocus={collapsed ? (e) => showTip(e, 'Menüyü genişlet') : undefined}
            onMouseLeave={() => setTip(null)} onBlur={() => setTip(null)}>
            {collapsed ? <PanelLeftOpen className="h-[18px] w-[18px]" aria-hidden /> : <PanelLeftClose className="h-[18px] w-[18px]" aria-hidden />}
          </button>
        </div>
      </div>
    </div>
  )

  return (
    <>
      <aside aria-label="Kenar çubuğu" className={cn('fixed top-[var(--banner-h,0px)] bottom-0 left-0 z-30 hidden py-2 pl-2 transition-[width] duration-300 ease-out lg:block', desktopCollapsed ? 'w-[72px]' : 'w-64')}>
        <div className="snow-cap h-full overflow-hidden rounded-[24px] bg-dock text-dock-fg shadow-[0_18px_40px_-24px_rgb(8_14_28/0.7)] dark:border dark:border-line">{renderNav(desktopCollapsed)}</div>
        {desktopCollapsed && tip && (
          <div id="nav-tip" role="tooltip" style={{ top: tip.top }}
            className="pointer-events-none fixed left-[80px] z-50 -translate-y-1/2 animate-fade rounded-xl bg-fg px-3 py-1.5 text-xs font-semibold whitespace-nowrap text-canvas shadow-pop">
            {tip.label}
          </div>
        )}
      </aside>
      {mobileNav && (
        <div className="fixed inset-x-0 top-[var(--banner-h,0px)] bottom-0 z-40 lg:hidden">
          <div className="absolute inset-0 animate-fade bg-[#0a1020]/65" onClick={() => setMobileNav(false)} aria-hidden />
          <aside ref={drawerRef} role="dialog" aria-modal="true" aria-label="Ana menü" onKeyDown={trapTab}
            className="absolute inset-y-0 left-0 w-72 max-w-[85vw] animate-drawer-left rounded-r-[28px] bg-dock text-dock-fg shadow-pop">{renderNav(false)}</aside>
        </div>
      )}
      {/* Telefonda başparmakla erişilen hızlı gezinme */}
      <nav aria-label="Hızlı gezinme" className="fixed inset-x-3 bottom-3 z-30 flex items-stretch justify-between rounded-[22px] bg-dock p-1.5 text-dock-muted shadow-pop lg:hidden dark:border dark:border-line">
        {([['/', 'Panel', LayoutDashboard, 0], ['/tickets', 'Destek', Ticket, 0], ['/apps', 'Süreçler', Blocks, counters.approvals], ['/messages', 'Sohbet', MessageCircle, counters.messages]] as const).map(([to, label, Icon, count]) => (
          <NavLink key={to} to={to} end={to === '/'} className={({ isActive }) => cn('relative flex min-w-0 flex-1 flex-col items-center gap-0.5 rounded-2xl py-1.5 text-[10.5px] font-semibold transition-colors', isActive ? 'bg-[#898bff]/22 text-white' : 'hover:text-white')}>
            <Icon className="h-[19px] w-[19px]" />{label}
            {count > 0 && <span aria-hidden className="absolute top-1 right-[calc(50%-16px)] h-2 w-2 rounded-full bg-amber" />}
          </NavLink>
        ))}
        <button type="button" onClick={() => setMobileNav(true)} className="flex min-w-0 flex-1 cursor-pointer flex-col items-center gap-0.5 rounded-2xl py-1.5 text-[10.5px] font-semibold hover:text-white">
          <Menu className="h-[19px] w-[19px]" />Daha
        </button>
      </nav>
    </>
  )
}

function NotificationBell() {
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const nav = useNavigate()
  const qc = useQueryClient()
  const { notifications: count } = useCounters()
  const list = useQuery({ queryKey: ['notifications', 'menu'], queryFn: () => api.get<NotificationItem[]>('/notifications', { take: 8 }), enabled: open })
  const readAll = useMutation({ mutationFn: () => api.post('/notifications/read-all'), onSuccess: () => qc.invalidateQueries({ queryKey: ['notif-count'] }).then(() => list.refetch()) })
  useEffect(() => {
    const h = (e: MouseEvent) => ref.current && !ref.current.contains(e.target as Node) && setOpen(false)
    document.addEventListener('mousedown', h)
    return () => document.removeEventListener('mousedown', h)
  }, [])
  const openItem = async (n: NotificationItem) => {
    if (!n.isRead) await api.post(`/notifications/${n.id}/read`).catch(() => {})
    qc.invalidateQueries({ queryKey: ['notif-count'] })
    setOpen(false)
    if (n.link) nav(n.link)
  }
  return (
    <div className="relative" ref={ref}>
      <button className="btn-ghost btn-icon relative" onClick={() => setOpen((v) => !v)} aria-label={`Bildirimler (${count} okunmamış)`} aria-expanded={open}>
        <Bell key={count} className={cn('h-[18px] w-[18px]', count > 0 && 'ring-bell')} />
        {count > 0 && <span key={count} className="absolute top-1 right-1 grid h-4 min-w-4 animate-pop place-items-center rounded-md bg-amber px-1 text-[9px] font-bold text-[#17243b]">{count > 9 ? '9+' : count}</span>}
      </button>
      {open && (
        <div className="fixed inset-x-3 top-[calc(var(--banner-h,0px)+68px)] z-40 animate-in overflow-hidden rounded-[22px] border border-line bg-raised shadow-pop sm:absolute sm:inset-x-auto sm:top-full sm:right-0 sm:mt-2 sm:w-[380px]">
          <div className="flex items-center justify-between bg-canvas-2 px-4 py-3">
            <span className="font-display text-base font-bold">Bildirimler</span>
            <button className="btn-ghost btn-sm" disabled={count === 0 || readAll.isPending} onClick={() => readAll.mutate()}><CheckCheck className="h-3.5 w-3.5" /> Tümünü okundu yap</button>
          </div>
          <div className="stagger max-h-96 space-y-1 overflow-y-auto p-2 scroll-thin">
            {list.isLoading && <div className="grid place-items-center p-6"><Spinner /></div>}
            {list.data?.length === 0 && <div className="p-6 text-center text-sm muted">Bildiriminiz yok.</div>}
            {list.data?.map((n) => (
              <button key={n.id} onClick={() => openItem(n)} className={cn('flex w-full cursor-pointer gap-3 rounded-2xl px-3 py-2.5 text-left transition-colors hover:bg-canvas-2', !n.isRead && 'bg-primary/7')}>
                <span className={cn('mt-1.5 h-2 w-2 shrink-0 rounded-full', n.isRead ? 'bg-line' : 'bg-primary')} />
                <span className="min-w-0">
                  <span className="block text-[13px] font-semibold text-fg">{n.title}</span>
                  <span className="line-clamp-2 block text-xs muted">{n.message}</span>
                  <span className="mt-1 block text-[11px] text-muted">{fmt.relative(n.createdAt)}</span>
                </span>
              </button>
            ))}
          </div>
          <Link to="/notifications" onClick={() => setOpen(false)} className="block border-t border-line py-3 text-center text-xs font-bold text-primary hover:bg-primary/8">Bildirim merkezini aç</Link>
        </div>
      )}
    </div>
  )
}

function UserMenu() {
  const user = useAuth((s) => s.user)!
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const qc = useQueryClient()
  useEffect(() => {
    const h = (e: MouseEvent) => ref.current && !ref.current.contains(e.target as Node) && setOpen(false)
    document.addEventListener('mousedown', h)
    return () => document.removeEventListener('mousedown', h)
  }, [])
  const [askWipe, setAskWipe] = useState(false)
  const startLogout = async () => {
    setOpen(false)
    if (await hasLocalDevice(user.id)) setAskWipe(true)
    else await logout(false)
  }
  const logout = async (wipe: boolean) => {
    if (wipe) await forgetLocalDevice(user.id)
    await api.post('/auth/logout').catch(() => {})
    qc.clear()
    useAuth.getState().clear()
    // Tam sayfa geçişi: bellekteki tüm durum (sorgu önbelleği, gerçek zamanlı bağlantı) temizlenir ve
    // korumalı sayfanın "/welcome" yönlendirmesi çıkış yönlendirmesinin önüne geçemez.
    window.location.replace('/login')
  }
  return (
    <div className="relative" ref={ref}>
      <button className="flex cursor-pointer items-center gap-2.5 rounded-full border border-line bg-surface p-1 transition-colors hover:border-primary/60 md:pr-3.5" onClick={() => setOpen((v) => !v)} aria-expanded={open}>
        <Avatar name={user.fullName} size={30} userId={user.id} photoId={user.photoFileId} />
        <span className="hidden text-left leading-tight md:block">
          <span className="block text-[13px] font-semibold text-fg">{user.fullName}</span>
          <span className="block max-w-40 truncate text-[11px] muted">{user.jobTitle ?? roleLabel[user.roles[0]?.code]}</span>
        </span>
      </button>
      {open && (
        <div className="absolute right-0 z-40 mt-2 w-72 animate-in overflow-hidden rounded-[22px] border border-line bg-raised p-2 shadow-pop">
          <div className="rounded-2xl bg-canvas-2 px-3.5 py-3">
            <div className="text-sm font-semibold text-fg">{user.fullName}</div>
            <div className="truncate text-xs muted">{user.email}</div>
            <div className="mt-2 flex flex-wrap gap-1">{user.roles.filter((r) => r.code !== 'EMPLOYEE').map((r) => <span key={r.code} className="chip bg-primary/14 text-primary">{r.name}</span>)}</div>
          </div>
          <div className="my-1.5 h-px bg-line" />
          <Link to="/profile" onClick={() => setOpen(false)} className="flex items-center gap-2.5 rounded-xl px-3 py-2.5 text-sm font-medium transition-all hover:bg-primary/8 hover:pl-4"><UserRoundCog className="h-4 w-4 text-muted" /> Profilim</Link>
          <Link to="/profile?tab=security" onClick={() => setOpen(false)} className="flex items-center gap-2.5 rounded-xl px-3 py-2.5 text-sm font-medium transition-all hover:bg-primary/8 hover:pl-4"><ShieldCheck className="h-4 w-4 text-muted" /> Parola ve güvenlik</Link>
          <Link to="/releases" onClick={() => setOpen(false)} className="flex items-center gap-2.5 rounded-xl px-3 py-2.5 text-sm font-medium transition-all hover:bg-primary/8 hover:pl-4"><History className="h-4 w-4 text-muted" /> Sürüm geçmişi</Link>
          <button onClick={startLogout} className="flex w-full cursor-pointer items-center gap-2.5 rounded-xl px-3 py-2.5 text-sm font-semibold text-danger-fg hover:bg-danger/10"><LogOut className="h-4 w-4" /> Çıkış yap</button>
        </div>
      )}
      <Modal open={askWipe} onClose={() => setAskWipe(false)} title="Ortak bilgisayar mı?" size="sm"
        footer={<>
          <button className="btn-secondary" onClick={() => logout(false)}>Hayır, mesajlar kalsın</button>
          <button className="btn-primary" onClick={() => logout(true)}>Evet, sil ve çık</button>
        </>}>
        <p className="text-sm muted">Bu tarayıcıda şifreli mesaj geçmişiniz duruyor. Silerseniz bu cihazdaki eski mesajlar geri getirilemez.</p>
      </Modal>
    </div>
  )
}

/** ⌘K / Ctrl+K: sayfa, uygulama ve çalışan araması */
function CommandPalette({ onClose }: { onClose: () => void }) {
  const [q, setQ] = useState('')
  const [idx, setIdx] = useState(0)
  const nav = useNavigate()
  const { can } = useCan()
  const settled = useDebounced(q)
  const apps = useQuery({ queryKey: ['apps'], queryFn: () => api.get<AppEntry[]>('/apps'), staleTime: 60000 })
  const people = useQuery({ queryKey: ['cmd-people', settled], queryFn: () => api.get<Paged<DirectoryEntry>>('/directory', { search: settled, pageSize: 5 }), enabled: settled.length >= 2 })
  const items = useMemo(() => {
    const term = q.toLocaleLowerCase('tr-TR')
    const pages = NAV.flatMap((g) => g.items).filter((i) => !i.perms || can(...i.perms)).map((i) => ({ key: 'p' + i.to, label: i.label, sub: 'Sayfa', to: i.to, icon: <i.icon className="h-4 w-4" /> }))
    const appItems = (apps.data ?? []).map((a) => ({ key: 'a' + a.key, label: a.name, sub: a.module, to: a.route, icon: <DynamicIcon name={a.icon} className="h-4 w-4" /> }))
    const ticket = /^#?\d+$/.test(q.trim()) ? [{ key: 't', label: `Talep #${q.replace('#', '')}`, sub: 'Talebe git', to: `/tickets/${q.replace('#', '')}`, icon: <Ticket className="h-4 w-4" /> }] : []
    const actions = [{ key: 'new', label: 'Yeni destek talebi', sub: 'Eylem', to: '/tickets/new', icon: <Plus className="h-4 w-4" /> }]
    const ppl = (people.data?.items ?? []).map((p) => ({ key: 'u' + p.id, label: p.fullName, sub: `${p.jobTitle ?? ''} · ${p.department?.name ?? ''}`, to: `/directory?u=${p.id}`, icon: <Avatar name={p.fullName} size={18} /> }))
    return [...ticket, ...actions, ...pages, ...appItems].filter((i) => !term || i.label.toLocaleLowerCase('tr-TR').includes(term) || i.sub.toLocaleLowerCase('tr-TR').includes(term)).slice(0, 12).concat(ppl)
  }, [q, apps.data, people.data, can])
  const go = (to: string) => { onClose(); nav(to) }
  return (
    <div className="fixed inset-0 z-50 flex items-start justify-center p-3 pt-[9vh]" role="dialog" aria-modal="true" aria-label="Hızlı arama">
      <div className="absolute inset-0 animate-fade bg-[#0a1020]/60 backdrop-blur-sm" onClick={onClose} />
      <div className="relative w-full max-w-2xl animate-in overflow-hidden rounded-[28px] border border-line bg-raised shadow-pop">
        <div className="flex items-center gap-3 border-b-2 border-primary px-5">
          <Search className="h-5 w-5 shrink-0 text-primary" />
          <input autoFocus value={q} onChange={(e) => { setQ(e.target.value); setIdx(0) }} placeholder="Sayfa, uygulama, çalışan veya #talep no…" className="h-16 min-w-0 flex-1 bg-transparent font-display text-base outline-none"
            onKeyDown={(e) => {
              if (e.key === 'ArrowDown') { e.preventDefault(); setIdx((i) => Math.min(items.length - 1, i + 1)) }
              if (e.key === 'ArrowUp') { e.preventDefault(); setIdx((i) => Math.max(0, i - 1)) }
              if (e.key === 'Enter' && items[idx]) go(items[idx].to)
              if (e.key === 'Escape') onClose()
            }} />
          <span className="kbd">ESC</span>
        </div>
        <ul className="max-h-[55vh] overflow-y-auto p-2 scroll-thin">
          {items.length === 0 && <li className="p-6 text-center text-sm muted">Sonuç bulunamadı.</li>}
          {items.map((i, n) => (
            <li key={i.key}>
              <button onMouseEnter={() => setIdx(n)} onClick={() => go(i.to)} className={cn('flex w-full items-center gap-3 rounded-2xl px-3 py-2 text-left', n === idx && 'bg-primary/10')}>
                <span className={cn('grid h-9 w-9 shrink-0 place-items-center rounded-xl transition-colors', n === idx ? 'bg-primary text-on-primary' : 'bg-canvas-2 text-muted')}>{i.icon}</span>
                <span className="min-w-0 flex-1"><span className="block truncate text-sm font-medium text-fg">{i.label}</span><span className="block truncate text-xs muted">{i.sub}</span></span>
              </button>
            </li>
          ))}
        </ul>
      </div>
    </div>
  )
}

/** Bulunulan yer: menü grubu › sayfa › alt görünüm */
function Breadcrumbs() {
  const { pathname } = useLocation()
  const hit = NAV.flatMap((g) => g.items.map((i) => ({ ...i, group: g.title })))
    .filter((i) => (i.to === '/' ? pathname === '/' : pathname === i.to || pathname.startsWith(i.to + '/')))
    .sort((a, b) => b.to.length - a.to.length)[0]
  const other: [string, string, string][] = [['/profile', 'Hesap', 'Profilim'], ['/releases', 'Hesap', 'Sürümler'], ['/submissions', 'İş Akışları', 'Başvuru']]
  const fallback = other.find(([k]) => pathname.startsWith(k))
  const group = hit?.group ?? fallback?.[1] ?? 'StajDesk'
  const label = hit?.label ?? fallback?.[2] ?? 'Sayfa'
  const rest = hit && pathname !== hit.to ? pathname.slice(hit.to.length + 1) : ''
  const restLabel = !rest ? '' : rest === 'new' ? 'Yeni kayıt' : /^\d+$/.test(rest) ? `#${rest}` : 'Detay'
  return (
    <nav aria-label="Konum" className="hidden w-56 min-w-0 shrink md:block">
      <div className="text-[10.5px] font-semibold tracking-[0.16em] text-muted uppercase">{group}</div>
      <div key={pathname} className="flex min-w-0 animate-in items-center gap-1.5 font-display text-[15px] font-bold text-fg">
        {restLabel && hit ? <Link to={hit.to} className="truncate text-muted hover:text-primary">{label}</Link> : <span aria-current="page" className="truncate">{label}</span>}
        {restLabel && <><ChevronRight className="h-3.5 w-3.5 shrink-0 text-muted" aria-hidden /><span aria-current="page" className="shrink-0">{restLabel}</span></>}
      </div>
    </nav>
  )
}

function Topbar() {
  const { theme, toggleTheme, setMobileNav } = useUi()
  const { messages } = useCounters()
  const { pathname } = useLocation()
  const [cmd, setCmd] = useState(false)
  const [scrolled, setScrolled] = useState(false)
  useEffect(() => {
    const h = (e: KeyboardEvent) => { if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); setCmd(true) } }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [])
  useEffect(() => {
    const h = () => setScrolled(window.scrollY > 8)
    h()
    window.addEventListener('scroll', h, { passive: true })
    return () => window.removeEventListener('scroll', h)
  }, [])
  // Sayfanın kendi "yeni talep" eylemi varsa ya da sohbet ekranındaysa üst çubukta yinelenmez
  const quickTicket = !pathname.startsWith('/tickets') && pathname !== '/messages'
  return (
    <header className={cn('sticky top-[var(--banner-h,0px)] z-20 flex h-[72px] items-center gap-2 border-b px-3 transition-colors duration-300 sm:gap-3 sm:px-6 lg:px-8 2xl:px-10',
      scrolled ? 'border-line bg-canvas/85 backdrop-blur-xl' : 'border-transparent')}>
      <button className="btn-secondary btn-icon shrink-0 lg:hidden" onClick={() => setMobileNav(true)} aria-label="Menüyü aç"><Menu className="h-5 w-5" /></button>
      <Breadcrumbs />
      <button onClick={() => setCmd(true)} aria-label="Hızlı arama (Ctrl K)" className="group flex h-11 w-full max-w-md min-w-0 cursor-pointer items-center gap-2.5 rounded-full border border-line bg-surface px-4 text-sm text-muted transition-all hover:border-primary/60 hover:shadow-soft">
        <Search className="h-4 w-4 shrink-0 transition-colors group-hover:text-primary" /><span className="min-w-0 flex-1 truncate text-left">Ara: sayfa, uygulama, çalışan…</span><span className="kbd hidden sm:inline">Ctrl K</span>
      </button>
      <div className="ml-auto flex shrink-0 items-center gap-0.5 sm:gap-1.5">
        {quickTicket && <Link to="/tickets/new" className="btn-primary hidden sm:inline-flex" aria-label="Talep aç"><Plus className="h-4 w-4" /><span className="hidden xl:inline">Talep aç</span></Link>}
        <Link to="/messages" className="btn-ghost btn-icon relative hidden sm:inline-flex" aria-label={`Mesajlar (${messages} okunmamış)`}>
          <MessageCircle className="h-[19px] w-[19px]" />
          {messages > 0 && <span className="absolute top-2 right-2 h-2 w-2 rounded-full bg-amber ring-2 ring-canvas" />}
        </Link>
        <NotificationBell />
        <button className="btn-ghost btn-icon" onClick={toggleTheme} aria-label={theme === 'dark' ? 'Açık temaya geç' : 'Koyu temaya geç'}>
          <span key={theme} className="animate-pop">{theme === 'dark' ? <Sun className="h-[19px] w-[19px]" /> : <Moon className="h-[19px] w-[19px]" />}</span>
        </button>
        <UserMenu />
      </div>
      {cmd && <CommandPalette onClose={() => setCmd(false)} />}
    </header>
  )
}

/** Ortak altlık: logo, marka adı, ince ayırıcı çizgi ve sürüm numarası (Sürüm Geçmişi'ne bağlanır). İçeriğin altında doğal akışta durur. */
function PortalFooter() {
  return (
    <footer className="mt-auto border-t border-line pb-24 lg:pb-0">
      <div className="mx-auto flex w-full max-w-[2400px] flex-wrap items-center justify-between gap-x-4 gap-y-2 px-4 py-4 sm:px-6 lg:px-8 2xl:px-10">
        <Link to="/" className="inline-flex items-center gap-2.5" aria-label="StajDesk ana sayfa">
          <Logo compact />
          <span className="font-display text-sm font-bold text-fg">StajDesk</span>
        </Link>
        <Link to="/releases" className="rounded-full border border-line px-3 py-1 font-display text-xs font-semibold muted hover:border-primary hover:text-primary" aria-label={`Sürüm ${withV(APP_VERSION)}, sürüm geçmişini aç`}>{withV(APP_VERSION)}</Link>
      </div>
    </footer>
  )
}

/** Demo oturumunda her sayfanın üstünde durur: değişiklik düğmelerinin neden çalışmadığı baştan belli olsun. */
export function DemoNotice() {
  const isDemo = useAuth((s) => s.user?.isDemo)
  if (!isDemo) return null
  return (
    <div role="note" className="mb-4 rounded-2xl border border-amber/30 bg-amber/15 px-4 py-2.5 text-sm text-amber-fg">
      <b>Demo: değişiklik kapalı.</b> Ekranları gezebilirsiniz; kaydetme, silme ve gönderme çalışmaz. Kişiler ve kayıtlar örnektir.
    </div>
  )
}

export function PortalLayout() {
  const collapsed = useUi((s) => s.sidebarCollapsed)
  const navigate = useNavigate()
  const location = useLocation()
  const pathRef = useRef(location.pathname)
  useEffect(() => { pathRef.current = location.pathname }, [location.pathname])
  const onNotify = useCallback((n: RealtimeNotification) => showRealtimeToast(n, navigate, pathRef.current), [navigate])
  useRealtime(onNotify)
  // Sayfa geçişi: içerik yeniden bağlanmadan yalnızca giriş animasyonu baştan oynatılır (form durumu korunur)
  const main = useRef<HTMLElement>(null)
  useLayoutEffect(() => {
    const el = main.current
    if (!el) return
    el.classList.remove('animate-page')
    void el.offsetWidth
    el.classList.add('animate-page')
  }, [location.pathname])
  return (
    <div className="workspace-bg min-h-screen">
      <a href="#main" className="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:rounded-full focus:bg-surface focus:px-4 focus:py-2 focus:font-semibold">İçeriğe geç</a>
      <UpdateBanner />
      <Sidebar />
      {/* pt: yeni sürüm şeridi görünürken (--banner-h) içerik şeridin altından başlar; şerit yokken 0 */}
      <div className={cn('flex min-h-screen flex-col pt-[var(--banner-h,0px)] lg:transition-[padding] lg:duration-300', collapsed ? 'lg:pl-[72px]' : 'lg:pl-64')}>
        <Topbar />
        {/* İçerik, menü ve üst çubuktan kalan genişliği kullanır. 2400 px üstü (ultra geniş ekran) okunabilirlik için sınırlı;
            dar okuma sayfaları (duyuru, makale, form) kendi max-w sınırını sayfa içinde taşır. */}
        <main ref={main} id="main" className="mx-auto w-full max-w-[2400px] flex-1 px-4 pt-3 pb-8 sm:px-6 lg:px-8 lg:pb-12 2xl:px-10">
          <DemoNotice />
          <Outlet />
        </main>
        <PortalFooter />
      </div>
    </div>
  )
}

export function Guard({ perms, children }: { perms: string[]; children: ReactNode }) {
  const { can } = useCan()
  if (!can(...perms))
    return (
      <div className="card-ink mx-auto mt-10 max-w-lg p-10 text-center">
        <span className="mx-auto grid h-14 w-14 place-items-center rounded-[18px] bg-white/10 text-amber"><ShieldCheck className="h-6 w-6" /></span>
        <h2 className="mt-4 text-2xl font-bold">Bu sayfaya erişim yetkiniz yok</h2>
        <p className="mt-2 text-sm muted">Yetkiye ihtiyacınız olduğunu düşünüyorsanız Erişim Yönetimi uygulamasından talep oluşturabilirsiniz.</p>
        <Link to="/apps/access-request" className="btn-primary mt-6">Erişim talebi oluştur</Link>
      </div>
    )
  return <>{children}</>
}
