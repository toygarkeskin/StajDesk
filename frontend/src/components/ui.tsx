import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { AlertTriangle, ChevronLeft, ChevronRight, FileUp, Inbox, Loader2, Paperclip, RotateCw, Search, X } from 'lucide-react'
import { cloneElement, isValidElement, useEffect, useId, useRef, useState, type InputHTMLAttributes, type ReactElement, type ReactNode, type Ref } from 'react'
import { createPortal } from 'react-dom'
import { api, errorMessage } from '@/lib/api'
import { ConfirmCtx, type ConfirmOpts } from './confirm'
import { useEscape } from './useEscape'
import { useDialogFocus } from './useDialogFocus'
import { fmt, toneColor } from '@/lib/format'
import { useDebounced } from '@/lib/useDebounced'
import { usePhotoUrl } from '@/lib/photo'
import type { DirectoryEntry, FileDto, Paged } from '@/lib/types'
import { avatarColor, cn } from '@/lib/utils'
import { useExitGhost, useSlidingPill } from '@/lib/motion'
import { CountUp } from './CountUp'

// ---------------------------------------------------------------- Rozet
type Tone = 'gray' | 'blue' | 'amber' | 'green' | 'red' | 'violet' | 'brand' | 'cyan'
const tones: Record<Tone, string> = {
  gray: 'bg-canvas-2 text-muted',
  blue: 'bg-sky-100 text-sky-800 dark:bg-sky-400/14 dark:text-sky-300',
  amber: 'bg-amber/20 text-amber-fg',
  green: 'bg-teal/14 text-teal-fg',
  red: 'bg-danger/12 text-danger-fg',
  violet: 'bg-violet-100 text-violet-800 dark:bg-violet-400/14 dark:text-violet-300',
  brand: 'bg-primary/12 text-primary',
  cyan: 'bg-cyan-100 text-cyan-800 dark:bg-cyan-400/14 dark:text-cyan-300',
}
const dots: Record<Tone, string> = { gray: 'bg-muted', blue: 'bg-sky-500', amber: 'bg-amber', green: 'bg-teal', red: 'bg-danger', violet: 'bg-violet-500', brand: 'bg-primary', cyan: 'bg-cyan-500' }

export function Badge({ tone = 'gray', dot, children, className }: { tone?: Tone; dot?: boolean; children: ReactNode; className?: string }) {
  return (
    <span className={cn('chip', tones[tone], className)}>
      {dot && <span className={cn('h-1.5 w-1.5 rounded-[2px] rotate-45', dots[tone])} />}
      {children}
    </span>
  )
}

export function ColorDot({ color, label }: { color: string; label: string }) {
  return (
    <span className="inline-flex items-center gap-1.5 text-[13px]">
      <span className="h-2 w-2 shrink-0 rounded-full" style={{ background: color }} />
      <span className="truncate">{label}</span>
    </span>
  )
}

// ---------------------------------------------------------------- Yerleşim
export function PageHeader({ title, description, actions, back, eyebrow }: { title: string; description?: ReactNode; actions?: ReactNode; back?: ReactNode; eyebrow?: ReactNode }) {
  return (
    <div className="mb-7 flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
      <div className="min-w-0">
        {back}
        {eyebrow && <div className="eyebrow mb-2">{eyebrow}</div>}
        <h1 className="text-[28px] font-bold leading-[1.08] sm:text-[36px]">{title}</h1>
        <span aria-hidden className="mt-3 flex gap-1"><i className="grow-x h-1 w-10 rounded-full bg-primary" /><i className="h-1 w-2 rounded-full bg-teal" /><i className="h-1 w-1 rounded-full bg-amber" /></span>
        {description && <p className="mt-2.5 max-w-2xl text-[15px] leading-6 muted">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  )
}

export function Card({ title, actions, children, className, bodyClass, footer, span, reveal }: { title?: ReactNode; actions?: ReactNode; children: ReactNode; className?: string; bodyClass?: string; footer?: ReactNode; span?: number; reveal?: boolean }) {
  return (
    // span: BalancedGrid içinde kaç sütun kaplayacağı (ızgara dışında kullanılmaz)
    <section data-reveal={reveal ? '' : undefined} className={cn('card flex flex-col', className)} style={span ? { gridColumn: `span ${span} / span ${span}` } : undefined}>
      {(title || actions) && (
        <header className="card-header">
          <h2 className="card-title">{title}</h2>
          {actions && <div className="flex items-center gap-2">{actions}</div>}
        </header>
      )}
      {/* flex-1: kart ızgarada satır yüksekliğine uzatıldığında gövde boşluğu kendisi alır, altta ölü şerit kalmaz */}
      <div className={cn('min-w-0 flex-1', bodyClass === '' ? 'py-2' : bodyClass ?? 'p-5')}>{children}</div>
      {footer && <footer className="border-t border-line px-5 py-3">{footer}</footer>}
    </section>
  )
}

export function StatCard({ label, value, hint, icon, tone = 'brand', onClick }: { label: string; value: ReactNode; hint?: ReactNode; icon?: ReactNode; tone?: Tone; onClick?: () => void }) {
  return (
    <button type="button" onClick={onClick} disabled={!onClick}
      className={cn('card relative flex w-full flex-col overflow-hidden p-4 pb-5 text-left', onClick && 'card-hover cursor-pointer')}>
      <span className="flex w-full items-center gap-2">
        {icon && <span className={cn('grid h-7 w-7 shrink-0 place-items-center rounded-[10px]', tones[tone])}>{icon}</span>}
        <span className="min-w-0 text-[12.5px] font-semibold muted">{label}</span>
      </span>
      <span className="mt-3 font-display text-[34px] leading-none font-bold text-fg">{typeof value === 'number' ? <CountUp value={value} /> : value}</span>
      {hint && <span className="mt-2 text-xs muted">{hint}</span>}
      <span aria-hidden className="grow-x absolute bottom-0 left-5 h-[3px] w-12 rounded-t-full" style={{ background: toneColor[tone] }} />
    </button>
  )
}

/** Tek panelde yan yana ölçüler: ayrı ayrı kutular yerine ince çizgilerle bölünmüş şerit. */
export function MetricStrip({ items, className }: { items: { label: ReactNode; value: ReactNode; hint?: ReactNode; tone?: Tone; onClick?: () => void; active?: boolean }[]; className?: string }) {
  return (
    <div className={cn('card flex flex-wrap overflow-hidden', className)}>
      {items.map((i, n) => {
        const body = <>
          <span className="flex items-center gap-2 text-xs font-semibold muted"><i className="h-2 w-2 rotate-45 rounded-[2px]" style={{ background: toneColor[i.tone ?? 'brand'] }} />{i.label}</span>
          <span className="mt-1.5 block font-display text-[26px] leading-none font-bold text-fg">{typeof i.value === 'number' ? <CountUp value={i.value} /> : i.value}</span>
          {i.hint && <span className="mt-1.5 block text-xs muted">{i.hint}</span>}
        </>
        const cls = cn('-mt-px -ml-px min-w-0 flex-[1_1_10rem] border-t border-l border-line px-5 py-4 text-left', i.active && 'bg-primary/8')
        return i.onClick
          ? <button key={n} type="button" onClick={i.onClick} aria-pressed={i.active} className={cn(cls, 'cursor-pointer transition-colors hover:bg-primary/6')}>{body}</button>
          : <div key={n} className={cls}>{body}</div>
      })}
    </div>
  )
}

/** `userId` + `photoId` verilirse İK'nın yüklediği fotoğraf gösterilir; yoksa ya da yüklenemezse baş harfler. */
export function Avatar({ name, size = 32, className, userId, photoId }: { name: string; size?: number; className?: string; userId?: string; photoId?: string | null }) {
  const src = usePhotoUrl(userId, photoId)
  return (
    <span className={cn('inline-grid shrink-0 place-items-center overflow-hidden rounded-[36%] font-display font-semibold text-white ring-2 ring-surface', className)}
      style={{ width: size, height: size, fontSize: size * 0.38, background: avatarColor(name) }} title={name}>
      {src ? <img src={src} alt="" className="h-full w-full object-cover" /> : fmt.initials(name)}
    </span>
  )
}

export function PersonCell({ name, sub }: { name: string; sub?: ReactNode }) {
  return (
    <div className="flex min-w-0 items-center gap-2.5">
      <Avatar name={name} size={28} />
      <div className="min-w-0">
        <div className="truncate font-semibold text-fg">{name}</div>
        {sub && <div className="truncate text-xs muted">{sub}</div>}
      </div>
    </div>
  )
}

export function Progress({ value, tone = 'brand', className }: { value: number; tone?: 'brand' | 'green' | 'amber'; className?: string }) {
  const c = tone === 'green' ? 'bg-teal' : tone === 'amber' ? 'bg-amber' : 'bg-primary'
  return (
    <div className={cn('h-2 w-full overflow-hidden rounded-full bg-canvas-2', className)}>
      <div className={cn('grow-x h-full rounded-full transition-[width] duration-700', c)} style={{ width: `${Math.max(0, Math.min(100, value))}%` }} />
    </div>
  )
}

// ---------------------------------------------------------------- Durumlar
export function Spinner({ className }: { className?: string }) {
  return <Loader2 className={cn('h-4 w-4 animate-spin', className)} aria-label="Yükleniyor" />
}

export function Skeleton({ className }: { className?: string }) {
  return <div className={cn('shimmer rounded-2xl', className)} />
}

export function SkeletonRows({ rows = 6 }: { rows?: number }) {
  return (
    <div className="space-y-3 p-5">
      {Array.from({ length: rows }).map((_, i) => (
        <div key={i} className="flex items-center gap-3">
          <Skeleton className="h-8 w-8 rounded-full" />
          <Skeleton className="h-4 flex-1" />
          <Skeleton className="h-4 w-24" />
        </div>
      ))}
    </div>
  )
}

export function EmptyState({ title, description, action, icon }: { title: string; description?: string; action?: ReactNode; icon?: ReactNode }) {
  return (
    <div className="flex flex-col items-center justify-center px-6 py-12 text-center">
      <div className="dot-grid mb-4 grid h-20 w-28 place-items-center text-muted">
        <span className="grid h-12 w-12 -rotate-6 place-items-center rounded-[16px_16px_16px_4px] border border-line bg-surface text-primary shadow-soft">{icon ?? <Inbox className="h-5 w-5" />}</span>
      </div>
      <div className="font-display text-base font-semibold text-fg">{title}</div>
      {description && <p className="mt-1 max-w-sm text-sm muted">{description}</p>}
      {action && <div className="mt-4">{action}</div>}
    </div>
  )
}

export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  return (
    <div className="mx-auto my-6 flex max-w-md flex-col items-center justify-center rounded-[24px] border border-danger/30 bg-danger/6 px-6 py-10 text-center">
      <div className="mb-3 grid h-12 w-12 place-items-center rounded-[16px_16px_16px_4px] bg-danger/14 text-danger-fg"><AlertTriangle className="h-5 w-5" /></div>
      <div className="font-display font-semibold text-fg">Veriler yüklenemedi</div>
      <p className="mt-1 max-w-sm text-sm muted">{errorMessage(error)}</p>
      {onRetry && <button className="btn-secondary btn-sm mt-4" onClick={onRetry}><RotateCw className="h-3.5 w-3.5" /> Tekrar dene</button>}
    </div>
  )
}

/** Form ve işlem geri bildirimi */
export function Alert({ tone = 'error', children }: { tone?: 'error' | 'success' | 'warning' | 'info'; children: ReactNode }) {
  const c = { error: 'border-danger bg-danger/8 text-danger-fg', success: 'border-teal bg-teal/10 text-teal-fg', warning: 'border-amber bg-amber/14 text-amber-fg', info: 'border-primary bg-primary/8 text-fg' }[tone]
  return <div role={tone === 'error' ? 'alert' : 'status'} className={cn('animate-in rounded-xl border-l-4 px-3.5 py-2.5 text-sm font-medium', c)}>{children}</div>
}

/** Sorgu durumunu tek yerden yönetir: yükleniyor / hata / boş / içerik */
export function QueryState<T>({ query, empty, skeleton, children }: { query: { data?: T; isLoading: boolean; error: unknown; refetch: () => void }; empty?: (d: T) => ReactNode | false; skeleton?: ReactNode; children: (d: T) => ReactNode }) {
  if (query.isLoading) return <>{skeleton ?? <SkeletonRows />}</>
  if (query.error) return <ErrorState error={query.error} onRetry={query.refetch} />
  if (query.data === undefined) return null
  const e = empty?.(query.data)
  if (e) return <>{e}</>
  return <>{children(query.data)}</>
}

// ---------------------------------------------------------------- Form öğeleri
type Labelable = ReactElement<{ id?: string; 'aria-describedby'?: string; 'aria-invalid'?: boolean | 'true' | 'false'; 'aria-required'?: boolean }>
const LABELABLE = new Set(['input', 'select', 'textarea'])

/**
 * Form alanı. Tek bir yerel input/select/textarea sarıldığında etiket (`htmlFor`), hata ve yardım metni (`aria-describedby`)
 * otomatik bağlanır: ekran okuyucu alanın adını okur, etikete tıklamak alana odaklar. Bileşen sarılıyorsa `htmlFor` ile bağlanır.
 */
export function Field({ label, error, help, required, children, className, htmlFor }: { label?: ReactNode; error?: string; help?: ReactNode; required?: boolean; children: ReactNode; className?: string; htmlFor?: string }) {
  const auto = useId()
  const native = isValidElement(children) && typeof children.type === 'string' && LABELABLE.has(children.type) ? (children as Labelable) : null
  const id = htmlFor ?? native?.props.id ?? (native ? `f${auto}` : undefined)
  const noteId = error || help ? `${id ?? auto}-note` : undefined
  const control = native
    ? cloneElement(native, {
        id,
        'aria-describedby': [native.props['aria-describedby'], noteId].filter(Boolean).join(' ') || undefined,
        'aria-invalid': error ? true : native.props['aria-invalid'],
        'aria-required': required || native.props['aria-required'] || undefined,
      })
    : children
  return (
    <div className={className}>
      {label && <label className="label" htmlFor={id}>{label}{required && <span className="ml-0.5 text-danger-fg" aria-hidden="true">*</span>}</label>}
      {control}
      {error ? <p id={noteId} className="error-text" role="alert">{error}</p> : help ? <p id={noteId} className="help">{help}</p> : null}
    </div>
  )
}

export function SearchInput({ value, onChange, placeholder = 'Ara…', className }: { value: string; onChange: (v: string) => void; placeholder?: string; className?: string }) {
  const [v, setV] = useState(value)
  // Dışarıdan değer değişirse (ör. filtre temizleme) yerel metni eşitle — efekt yerine render sırasında (React önerisi)
  const [prev, setPrev] = useState(value)
  if (value !== prev) { setPrev(value); setV(value) }
  useEffect(() => {
    const t = setTimeout(() => v !== value && onChange(v), 300)
    return () => clearTimeout(t)
  }, [v]) // eslint-disable-line react-hooks/exhaustive-deps
  return (
    <div className={cn('relative', className)}>
      <Search className="pointer-events-none absolute top-1/2 left-3.5 h-4 w-4 -translate-y-1/2 text-muted" />
      <input className="input !rounded-full !pl-10" value={v} onChange={(e) => setV(e.target.value)} placeholder={placeholder} aria-label={placeholder} />
    </div>
  )
}

export function Toggle({ checked, onChange, label, disabled }: { checked: boolean; onChange: (v: boolean) => void; label?: ReactNode; disabled?: boolean }) {
  return (
    <label className={cn('inline-flex cursor-pointer select-none items-center gap-2.5', disabled && 'opacity-50')}>
      <button type="button" role="switch" aria-checked={checked} disabled={disabled} onClick={() => onChange(!checked)}
        className={cn('relative h-6 w-11 shrink-0 cursor-pointer rounded-full border transition-colors', checked ? 'border-primary bg-primary' : 'border-line bg-canvas-2')}>
        <span className={cn('absolute top-[3px] left-[3px] h-4 w-4 rounded-full shadow transition-all duration-300', checked ? 'translate-x-5 bg-on-primary' : 'bg-muted')} />
      </button>
      {label && <span className="text-sm">{label}</span>}
    </label>
  )
}

export function Tabs<T extends string>({ value, onChange, tabs, className }: { value: T; onChange: (v: T) => void; tabs: { value: T; label: ReactNode; count?: number }[]; className?: string }) {
  const pill = useSlidingPill(value)
  return (
    <div className={cn('flex w-fit max-w-full gap-1 overflow-x-auto rounded-full border border-line bg-canvas-2 p-1 no-scrollbar', className)} role="tablist">
      {tabs.map((t) => (
        <button key={t.value} role="tab" aria-selected={value === t.value} onClick={() => onChange(t.value)}
          className={cn('relative isolate flex h-9 shrink-0 cursor-pointer items-center gap-2 rounded-full px-4 text-[13px] font-semibold transition-colors duration-200',
            value === t.value ? 'text-dock-fg' : 'text-muted hover:bg-surface hover:text-fg')}>
          {value === t.value && <span ref={pill} aria-hidden className="absolute inset-0 -z-10 rounded-full bg-dock shadow-soft" />}
          {t.label}
          {t.count != null && <span className={cn('rounded-md px-1.5 text-[11px] font-bold', value === t.value ? 'bg-amber text-[#17243b]' : 'bg-surface')}>{t.count}</span>}
        </button>
      ))}
    </div>
  )
}

export function Segmented<T extends string>({ value, onChange, options }: { value: T; onChange: (v: T) => void; options: { value: T; label: ReactNode; icon?: ReactNode }[] }) {
  const pill = useSlidingPill(value)
  return (
    <div className="inline-flex rounded-full border border-line bg-canvas-2 p-1">
      {options.map((o) => (
        <button key={o.value} type="button" onClick={() => onChange(o.value)} aria-pressed={value === o.value}
          className={cn('relative isolate flex h-8 cursor-pointer items-center gap-1.5 rounded-full px-3 text-xs font-semibold transition-colors', value === o.value ? 'text-primary' : 'text-muted hover:text-fg')}>
          {value === o.value && <span ref={pill} aria-hidden className="absolute inset-0 -z-10 rounded-full bg-surface shadow-soft" />}
          {o.icon}{o.label}
        </button>
      ))}
    </div>
  )
}

export function Pagination({ page, totalPages, total, onPage }: { page: number; totalPages: number; total: number; onPage: (p: number) => void }) {
  if (total === 0) return null
  const pages = Math.max(1, totalPages)
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 border-t border-line px-4 py-3 text-xs muted">
      <span>Toplam <b className="text-fg">{fmt.number(total)}</b> kayıt · Sayfa {page}/{pages}</span>
      <div className="flex items-center gap-2">
        <button className="btn-secondary btn-sm btn-icon" disabled={page <= 1} onClick={() => onPage(page - 1)} aria-label="Önceki sayfa"><ChevronLeft className="h-4 w-4" /></button>
        <span aria-hidden className="h-1.5 w-20 overflow-hidden rounded-full bg-canvas-2"><span className="block h-full rounded-full bg-primary transition-[width] duration-500" style={{ width: `${(page / pages) * 100}%` }} /></span>
        <button className="btn-secondary btn-sm btn-icon" disabled={page >= totalPages} onClick={() => onPage(page + 1)} aria-label="Sonraki sayfa"><ChevronRight className="h-4 w-4" /></button>
      </div>
    </div>
  )
}

/** Sayfalaması olmayan panolarda kayıtların tamamı gösterilmiyorsa bunu söyler; hepsi görünüyorsa hiçbir şey çizmez. */
export function LimitNote({ shown, total, hint }: { shown: number; total: number; hint: string }) {
  if (total <= shown) return null
  return <div className="mb-4"><Alert tone="warning">{fmt.number(total)} kaydın {fmt.number(shown)} tanesi gösteriliyor. {hint}</Alert></div>
}

// ---------------------------------------------------------------- Katmanlar

type ModalProps = { open: boolean; onClose: () => void; title: ReactNode; children: ReactNode; footer?: ReactNode; size?: 'sm' | 'md' | 'lg' }
/** Açıkken bağlanan kabuk: kapanınca kaldırılır, kapanış hareketi ve odak iadesi bu sırada çalışır. */
export function Modal({ open, ...props }: ModalProps) {
  return open ? <ModalShell {...props} /> : null
}

function ModalShell({ onClose, title, children, footer, size = 'md' }: Omit<ModalProps, 'open'>) {
  useEscape(onClose, true)
  const panel = useDialogFocus<HTMLDivElement>(true)
  const ghost = useExitGhost('translateY(16px) scale(0.98)')
  const titleId = useId()
  return createPortal(
    <div ref={ghost} aria-labelledby={titleId} className="fixed inset-0 z-50 flex items-end justify-center p-0 sm:items-center sm:p-4" role="dialog" aria-modal="true">
      <div className="absolute inset-0 animate-fade bg-[#0a1020]/60 backdrop-blur-sm" onClick={onClose} />
      <div ref={panel} tabIndex={-1} className={cn('relative flex max-h-[92dvh] w-full animate-sheet flex-col overflow-hidden rounded-t-[28px] border border-line bg-raised shadow-pop outline-none sm:rounded-[28px]',
        size === 'sm' ? 'sm:max-w-md' : size === 'lg' ? 'sm:max-w-3xl' : 'sm:max-w-xl')}>
        <span aria-hidden className="h-1 w-full shrink-0 bg-linear-to-r from-primary via-teal to-amber" />
        <div className="flex items-start justify-between gap-3 px-6 pt-5 pb-3">
          <h3 id={titleId} className="min-w-0 text-xl font-bold leading-snug">{title}</h3>
          <button className="btn-secondary btn-sm btn-icon shrink-0" onClick={onClose} aria-label="Kapat"><X className="h-4 w-4" /></button>
        </div>
        <div className="min-h-0 flex-1 overflow-y-auto px-6 pt-1 pb-5 scroll-thin">{children}</div>
        {footer && <div className="flex flex-wrap justify-end gap-2 bg-canvas-2 px-6 py-3.5">{footer}</div>}
      </div>
    </div>,
    document.body,
  )
}

type DrawerProps = { open: boolean; onClose: () => void; title: ReactNode; subtitle?: ReactNode; children: ReactNode; footer?: ReactNode; width?: string }
export function Drawer({ open, ...props }: DrawerProps) {
  return open ? <DrawerShell {...props} /> : null
}

function DrawerShell({ onClose, title, subtitle, children, footer, width = 'max-w-xl' }: Omit<DrawerProps, 'open'>) {
  useEscape(onClose, true)
  const panel = useDialogFocus<HTMLElement>(true)
  const ghost = useExitGhost('translateX(48px)')
  const titleId = useId()
  return createPortal(
    <div ref={ghost} aria-labelledby={titleId} className="fixed inset-0 z-50" role="dialog" aria-modal="true">
      <div className="absolute inset-0 animate-fade bg-[#0a1020]/45" onClick={onClose} />
      <aside ref={panel} tabIndex={-1} className={cn('absolute inset-0 flex w-full animate-drawer flex-col overflow-hidden bg-raised shadow-pop outline-none sm:inset-y-2.5 sm:right-2.5 sm:left-auto sm:w-[calc(100%-1.25rem)] sm:rounded-[24px] sm:border sm:border-line', width)}>
        <div className="flex items-start justify-between gap-3 border-b border-line bg-canvas-2 px-5 py-4">
          <div className="min-w-0 border-l-4 border-primary pl-3">
            <h3 id={titleId} className="truncate text-lg font-bold">{title}</h3>
            {subtitle && <div className="mt-0.5 text-xs muted">{subtitle}</div>}
          </div>
          <button className="btn-secondary btn-sm btn-icon shrink-0" onClick={onClose} aria-label="Kapat"><X className="h-4 w-4" /></button>
        </div>
        <div className="min-h-0 flex-1 overflow-y-auto px-5 py-5 scroll-thin">{children}</div>
        {footer && <div className="flex flex-wrap justify-end gap-2 border-t border-line px-5 py-3">{footer}</div>}
      </aside>
    </div>,
    document.body,
  )
}

// ---------------------------------------------------------------- Onay diyaloğu

export function ConfirmProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<(ConfirmOpts & { resolve: (v: string | false) => void }) | null>(null)
  const [text, setText] = useState('')
  const close = (v: string | false) => {
    state?.resolve(v)
    setState(null)
    setText('')
  }
  return (
    <ConfirmCtx.Provider value={(o) => new Promise((resolve) => setState({ ...o, resolve }))}>
      {children}
      <Modal open={!!state} onClose={() => close(false)} title={state?.title} size="sm"
        footer={<>
          <button className="btn-secondary" onClick={() => close(false)}>Vazgeç</button>
          <button className={state?.danger ? 'btn-danger' : 'btn-primary'} disabled={!!state?.input?.required && !text.trim()} onClick={() => close(text || 'ok')}>
            {state?.confirmText ?? 'Onayla'}
          </button>
        </>}>
        <div className="text-sm">{state?.message}</div>
        {state?.input && (
          <Field label={state.input.label} className="mt-4" required={state.input.required}>
            <textarea className="input" rows={3} maxLength={2000} autoFocus value={text} onChange={(e) => setText(e.target.value)} placeholder={state.input.placeholder} />
          </Field>
        )}
      </Modal>
    </ConfirmCtx.Provider>
  )
}

// ---------------------------------------------------------------- Kişi seçici (çalışan rehberinden arama)
export function UserPicker({ value, onChange, placeholder = 'Çalışan ara…', invalid }: { value?: { id: string; fullName: string } | null; onChange: (u: { id: string; fullName: string } | null) => void; placeholder?: string; invalid?: boolean }) {
  const [q, setQ] = useState('')
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const listId = useId()
  const term = useDebounced(q)
  const { data, isFetching } = useQuery({
    queryKey: ['directory-pick', term],
    queryFn: () => api.get<Paged<DirectoryEntry>>('/directory', { search: term, pageSize: 8 }),
    enabled: open,
    placeholderData: keepPreviousData,
  })
  useEffect(() => {
    const h = (e: MouseEvent) => ref.current && !ref.current.contains(e.target as Node) && setOpen(false)
    document.addEventListener('mousedown', h)
    return () => document.removeEventListener('mousedown', h)
  }, [])
  if (value)
    return (
      <div className="input flex items-center justify-between gap-2">
        <span className="flex min-w-0 items-center gap-2"><Avatar name={value.fullName} size={20} /><span className="truncate">{value.fullName}</span></span>
        <button type="button" className="text-muted hover:text-fg" onClick={() => onChange(null)} aria-label="Seçimi kaldır"><X className="h-4 w-4" /></button>
      </div>
    )
  return (
    <div className="relative" ref={ref}>
      <input className={cn('input', invalid && 'input-error')} value={q} placeholder={placeholder} aria-label={placeholder} onFocus={() => setOpen(true)} onChange={(e) => { setQ(e.target.value); setOpen(true) }}
        role="combobox" aria-expanded={open} aria-controls={listId} />
      {open && (
        <div id={listId} className="absolute z-30 mt-1 max-h-64 w-full overflow-y-auto rounded-lg border border-line bg-raised p-1 shadow-pop animate-in">
          {isFetching && !data && <div className="p-3 text-xs muted">Aranıyor…</div>}
          {data?.items.length === 0 && <div className="p-3 text-xs muted">Sonuç bulunamadı.</div>}
          {data?.items.map((u) => (
            <button type="button" key={u.id} className="flex w-full items-center gap-2.5 rounded-md px-2 py-1.5 text-left hover:bg-canvas-2"
              onClick={() => { onChange({ id: u.id, fullName: u.fullName }); setOpen(false); setQ('') }}>
              <Avatar name={u.fullName} size={26} />
              <span className="min-w-0">
                <span className="block truncate text-sm font-medium text-fg">{u.fullName}</span>
                <span className="block truncate text-xs muted">{u.jobTitle} · {u.department?.name}</span>
              </span>
            </button>
          ))}
        </div>
      )}
    </div>
  )
}

// ---------------------------------------------------------------- Dosya
export function FileUploader({ value, onChange, multiple, accept = '.pdf,.png,.jpg,.jpeg,.webp,.docx,.xlsx,.csv,.txt' }: { value: FileDto[]; onChange: (f: FileDto[]) => void; multiple?: boolean; accept?: string }) {
  const [busy, setBusy] = useState(false)
  const [err, setErr] = useState<string | null>(null)
  const input = useRef<HTMLInputElement>(null)
  const pick = async (files: FileList | null) => {
    if (!files?.length) return
    setBusy(true)
    setErr(null)
    try {
      const uploaded: FileDto[] = []
      for (const f of Array.from(files)) {
        if (f.size > 10 * 1024 * 1024) throw new Error(`${f.name}: dosya en fazla 10 MB olabilir.`)
        uploaded.push(await api.upload(f))
      }
      onChange(multiple ? [...value, ...uploaded] : uploaded.slice(0, 1))
    } catch (e) {
      setErr(errorMessage(e))
    } finally {
      setBusy(false)
      if (input.current) input.current.value = ''
    }
  }
  return (
    <div>
      {value.length > 0 && (
        <ul className="mb-2 space-y-1.5">
          {value.map((f) => (
            <li key={f.id} className="flex animate-in items-center justify-between gap-2 rounded-xl bg-canvas-2 px-3 py-2 text-sm">
              <span className="flex min-w-0 items-center gap-2"><Paperclip className="h-4 w-4 shrink-0 text-muted" /><span className="truncate">{f.fileName}</span><span className="text-xs muted">{fmt.bytes(f.size)}</span></span>
              <button type="button" className="text-muted hover:text-danger-fg" onClick={() => onChange(value.filter((x) => x.id !== f.id))} aria-label={`${f.fileName} kaldır`}><X className="h-4 w-4" /></button>
            </li>
          ))}
        </ul>
      )}
      {(multiple || value.length === 0) && (
        <button type="button" onClick={() => input.current?.click()} disabled={busy}
          onDragOver={(e) => e.preventDefault()} onDrop={(e) => { e.preventDefault(); pick(e.dataTransfer.files) }}
          className="group flex w-full cursor-pointer items-center gap-4 rounded-2xl border border-dashed border-muted/45 px-4 py-4 text-left text-sm muted transition hover:border-primary hover:bg-primary/6">
          <span className="grid h-11 w-11 shrink-0 place-items-center rounded-[14px] bg-primary/12 text-primary transition-transform group-hover:-translate-y-1">{busy ? <Spinner /> : <FileUp className="h-5 w-5" />}</span>
          <span className="min-w-0"><span className="block"><b className="text-fg">Dosya seçin</b> veya sürükleyip bırakın</span><span className="block text-xs">PDF, görsel, Word, Excel, CSV · en fazla 10 MB</span></span>
        </button>
      )}
      <input ref={input} type="file" className="hidden" accept={accept} multiple={multiple} onChange={(e) => pick(e.target.files)} />
      {err && <p className="error-text">{err}</p>}
    </div>
  )
}

export function FileList({ files }: { files: FileDto[] }) {
  if (files.length === 0) return null
  return (
    <ul className="flex flex-wrap gap-2">
      {files.map((f) => (
        <li key={f.id}>
          <button type="button" className="btn-secondary btn-sm" onClick={() => api.download(`/files/${f.id}`, f.fileName)}>
            <Paperclip className="h-3.5 w-3.5" /><span className="max-w-48 truncate">{f.fileName}</span><span className="muted">{fmt.bytes(f.size)}</span>
          </button>
        </li>
      ))}
    </ul>
  )
}

export function DefinitionList({ items }: { items: { label: string; value: ReactNode }[] }) {
  return (
    <dl className="text-sm">
      {items.map((i) => (
        <div key={i.label} className="flex items-baseline gap-2 py-2">
          <dt className="shrink-0 text-xs font-semibold muted">{i.label}</dt>
          <span aria-hidden className="min-w-3 flex-1 border-b border-dotted border-line" />
          <dd className="max-w-[65%] min-w-0 text-right font-semibold break-words text-fg">{i.value ?? '—'}</dd>
        </div>
      ))}
    </dl>
  )
}

/** Telefon alanı: harf yazılamaz; yalnızca rakam, +, boşluk, parantez ve tire kabul edilir. */
export function PhoneInput({ onChange, ...props }: InputHTMLAttributes<HTMLInputElement> & { ref?: Ref<HTMLInputElement> }) {
  return (
    <input className="input" type="tel" inputMode="tel" autoComplete="tel" placeholder="+90 5xx xxx xx xx" {...props}
      onChange={(e) => {
        const clean = e.target.value.replace(/[^\d+() -]/g, '')
        if (clean !== e.target.value) e.target.value = clean
        return onChange?.(e)
      }} />
  )
}
