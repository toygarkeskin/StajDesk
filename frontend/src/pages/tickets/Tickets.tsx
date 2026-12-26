import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { AlarmClock, Columns3, Download, MessageSquare, Paperclip, Plus, Rows3, SlidersHorizontal, X } from 'lucide-react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { Avatar, Badge, ColorDot, EmptyState, PageHeader, LimitNote, Pagination, QueryState, SearchInput, Segmented, Tabs } from '@/components/ui'
import { toneColor } from '@/lib/format'
import { toast } from 'sonner'
import { api, errorMessage } from '@/lib/api'
import { fmt, priorityMeta, statusMeta } from '@/lib/format'
import { useCategories, useDepartments, useGroups } from '@/lib/queries'
import { DepartmentOptions } from '@/components/DepartmentOptions'
import type { Paged, TicketListItem, TicketStatus } from '@/lib/types'
import { cn } from '@/lib/utils'
import { useCan } from '@/store/auth'

const statuses: TicketStatus[] = ['Open', 'InProgress', 'Pending', 'Resolved', 'Closed']

export default function Tickets() {
  const [sp, setSp] = useSearchParams()
  const nav = useNavigate()
  const { can } = useCan()
  const staff = can('tickets.manage', 'tickets.view_all', 'tickets.view_department')
  const view = (sp.get('view') ?? 'list') as 'list' | 'board'
  const scope = sp.get('scope') ?? (staff ? 'active' : 'mine')
  const page = Number(sp.get('page') ?? 1)
  const set = (k: string, v?: string | null) => {
    const n = new URLSearchParams(sp)
    if (v) n.set(k, v); else n.delete(k)
    if (k !== 'page') n.delete('page')
    setSp(n, { replace: true })
  }
  const params = {
    scope, page, pageSize: view === 'board' ? 120 : 15, sort: sp.get('sort') ?? 'newest', search: sp.get('q') ?? undefined,
    status: sp.get('status') ?? undefined, priority: sp.get('priority') ?? undefined, categoryId: sp.get('categoryId') ?? undefined,
    groupId: sp.get('groupId') ?? undefined, departmentId: sp.get('departmentId') ?? undefined,
  }
  const q = useQuery({ queryKey: ['tickets', params], queryFn: () => api.get<Paged<TicketListItem>>('/tickets', params), placeholderData: keepPreviousData })
  const categories = useCategories()
  const groups = useGroups()
  const departments = useDepartments()

  const scopes = staff
    ? [{ value: 'active', label: 'Açık talepler' }, { value: 'assigned', label: 'Bana atanan' }, { value: 'mygroups', label: 'Gruplarım' }, { value: 'unassigned', label: 'Atanmamış' }, { value: 'overdue', label: 'SLA aşımı' }, { value: 'mine', label: 'Açtıklarım' }, { value: 'all', label: 'Tümü' }]
    : [{ value: 'mine', label: 'Taleplerim' }, { value: 'all', label: 'Tümü' }]

  const activeFilters = ['q', 'status', 'priority', 'categoryId', 'groupId', 'departmentId'].filter((k) => sp.get(k)).length
  const clearFilters = () => {
    const n = new URLSearchParams(sp)
    for (const k of ['q', 'status', 'priority', 'categoryId', 'groupId', 'departmentId', 'page']) n.delete(k)
    setSp(n, { replace: true })
  }
  // Ekrandaki sekme, süzgeç, arama ve sıralamanın aynısı; yalnızca sayfalama yok
  const { page: _page, pageSize: _pageSize, ...filters } = params
  const exportCsv = () => api.download(`/tickets/export?${new URLSearchParams(Object.entries(filters).filter(([, v]) => v) as [string, string][])}`, 'talepler.csv').catch((e) => toast.error(errorMessage(e)))

  return (
    <div>
      <PageHeader eyebrow="Hizmet masası" title="Destek talepleri" description={staff ? 'Yetki kapsamınızdaki tüm talepler. Filtreleyin, atayın ve takip edin.' : 'Açtığınız talepler ve durumları.'}
        actions={<>
          {can('reports.view', 'reports.view_department', 'tickets.view_all') && <button className="btn-secondary" onClick={exportCsv}><Download className="h-4 w-4" /> CSV</button>}
          <Segmented value={view} onChange={(v) => set('view', v === 'list' ? null : v)} options={[{ value: 'list', label: 'Liste', icon: <Rows3 className="h-3.5 w-3.5" /> }, { value: 'board', label: 'Pano', icon: <Columns3 className="h-3.5 w-3.5" /> }]} />
          <Link to="/tickets/new" className="btn-primary"><Plus className="h-4 w-4" /> Yeni talep</Link>
        </>} />

      <Tabs value={scope} onChange={(v) => set('scope', v)} tabs={scopes} />

      {/* Gelişmiş filtre güvertesi */}
      <div className="card-flat mt-4 p-3">
        <div className="mb-2.5 flex items-center justify-between gap-2 px-1">
          <span className="flex items-center gap-2 font-display text-xs font-bold tracking-[0.14em] uppercase muted"><SlidersHorizontal className="h-3.5 w-3.5" /> Filtreler{activeFilters > 0 && <span className="rounded-md bg-primary px-1.5 text-on-primary">{activeFilters}</span>}</span>
          {activeFilters > 0 && <button type="button" className="link inline-flex cursor-pointer items-center gap-1" onClick={clearFilters}><X className="h-3.5 w-3.5" /> Temizle</button>}
        </div>
        <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-6">
          <SearchInput className="lg:col-span-2" value={sp.get('q') ?? ''} onChange={(v) => set('q', v)} placeholder="Başlık, açıklama veya #numara…" />
          <select className="input" value={params.status ?? ''} onChange={(e) => set('status', e.target.value)} aria-label="Durum">
            <option value="">Tüm durumlar</option>{statuses.map((s) => <option key={s} value={s}>{statusMeta[s].label}</option>)}
          </select>
          <select className="input" value={params.priority ?? ''} onChange={(e) => set('priority', e.target.value)} aria-label="Öncelik">
            <option value="">Tüm öncelikler</option>{(['Critical', 'High', 'Medium', 'Low'] as const).map((p) => <option key={p} value={p}>{priorityMeta[p].label}</option>)}
          </select>
          <select className="input" value={params.categoryId ?? ''} onChange={(e) => set('categoryId', e.target.value)} aria-label="Kategori">
            <option value="">Tüm kategoriler</option>{categories.data?.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
          {staff ? (
            <select className="input" value={params.groupId ?? ''} onChange={(e) => set('groupId', e.target.value)} aria-label="Grup">
              <option value="">Tüm gruplar</option>{groups.data?.filter((g) => g.isSupportGroup).map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
            </select>
          ) : (
            <select className="input" value={params.sort} onChange={(e) => set('sort', e.target.value)} aria-label="Sıralama">
              <option value="newest">En yeni</option><option value="updated">Son güncellenen</option><option value="oldest">En eski</option>
            </select>
          )}
          {staff && (
            <>
              <select className="input lg:col-span-2" value={params.departmentId ?? ''} onChange={(e) => set('departmentId', e.target.value)} aria-label="Departman">
                <option value="">Tüm departmanlar</option><DepartmentOptions departments={departments.data} />
              </select>
              <select className="input" value={params.sort} onChange={(e) => set('sort', e.target.value)} aria-label="Sıralama">
                <option value="newest">En yeni</option><option value="updated">Son güncellenen</option><option value="priority">Öncelik</option><option value="due">SLA hedefi</option><option value="oldest">En eski</option>
              </select>
            </>
          )}
        </div>
      </div>

      <div className="mt-4">
        <QueryState query={q} empty={(d) => d.items.length === 0 && (
          <div className="card"><EmptyState title="Talep bulunamadı" description="Filtreleri değiştirmeyi deneyin veya yeni bir talep oluşturun." action={<Link to="/tickets/new" className="btn-primary">Yeni talep</Link>} /></div>
        )}>
          {(d) => view === 'board' ? <><LimitNote shown={d.items.length} total={d.totalCount} hint="Diğerlerini görmek için süzgeç kullanın ya da liste görünümüne geçin." /><Board items={d.items} onOpen={(id) => nav(`/tickets/${id}`)} /></> : (
            <div>
              <ul className="stagger space-y-2.5">
                {d.items.map((t) => (
                  <li key={t.id}>
                    <Link to={`/tickets/${t.id}`} className="strip flex-wrap" style={{ '--strip': toneColor[priorityMeta[t.priority].tone] } as React.CSSProperties}>
                      <span className="grid h-11 w-14 shrink-0 place-items-center rounded-2xl bg-canvas-2 font-display text-sm font-bold muted">#{t.id}</span>
                      <span className="min-w-0 flex-[3_1_16rem]">
                        <span className="block truncate font-display text-[15px] font-semibold">{t.title}</span>
                        <span className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-xs muted">
                          <ColorDot color={t.categoryColor} label={t.categoryName} />
                          <span className="truncate">{t.requester.fullName}{t.departmentName && ` · ${t.departmentName}`}</span>
                          {t.commentCount > 0 && <span className="inline-flex items-center gap-1"><MessageSquare className="h-3 w-3" />{t.commentCount}</span>}
                          {t.attachmentCount > 0 && <span className="inline-flex items-center gap-1"><Paperclip className="h-3 w-3" />{t.attachmentCount}</span>}
                        </span>
                      </span>
                      <span className="flex min-w-0 flex-[1_1_9rem] items-center gap-2 text-xs">
                        {t.assignee ? <><Avatar name={t.assignee.fullName} size={28} /><span className="truncate font-semibold">{t.assignee.fullName}</span></> : <span className="rounded-full border border-dashed border-muted/50 px-3 py-1 muted">{t.groupName ?? 'Atanmamış'}</span>}
                      </span>
                      <span className="flex flex-wrap items-center gap-1.5">
                        <Badge tone={statusMeta[t.status].tone} dot>{statusMeta[t.status].label}</Badge>
                        <Badge tone={priorityMeta[t.priority].tone}>{priorityMeta[t.priority].label}</Badge>
                      </span>
                      <span className="ml-auto flex w-32 flex-col items-end text-[11px] muted">
                        {t.status === 'Resolved' || t.status === 'Closed' ? <span>—</span> : <span className={cn('inline-flex items-center gap-1 font-bold', t.isOverdue && 'text-danger-fg')}><AlarmClock className="h-3.5 w-3.5" />{fmt.relative(t.dueAt)}</span>}
                        <span>{fmt.relative(t.updatedAt)}</span>
                      </span>
                    </Link>
                  </li>
                ))}
              </ul>
              <div className="card mt-4 [&>div]:border-0"><Pagination page={d.page} totalPages={d.totalPages} total={d.totalCount} onPage={(p) => set('page', String(p))} /></div>
            </div>
          )}
        </QueryState>
      </div>
    </div>
  )
}

function Board({ items, onOpen }: { items: TicketListItem[]; onOpen: (id: number) => void }) {
  return (
    <div className="grid gap-4 overflow-x-auto pb-2 md:grid-cols-5">
      {statuses.map((s) => {
        const col = items.filter((t) => t.status === s)
        return (
          <div key={s} className="min-w-64 rounded-[20px] border-t-4 bg-canvas-2 p-2" style={{ borderTopColor: toneColor[statusMeta[s].tone] }}>
            <div className="flex items-center justify-between px-2 py-1.5">
              <Badge tone={statusMeta[s].tone} dot>{statusMeta[s].label}</Badge><span className="text-xs font-semibold muted">{col.length}</span>
            </div>
            <div className="stagger mt-1 space-y-2">
              {col.map((t) => (
                <button key={t.id} onClick={() => onOpen(t.id)} className="card card-hover w-full cursor-pointer !rounded-2xl p-3 text-left">
                  <div className="flex items-center justify-between text-[11px] muted"><span>#{t.id}</span><Badge tone={priorityMeta[t.priority].tone}>{priorityMeta[t.priority].label}</Badge></div>
                  <div className="mt-1.5 line-clamp-2 text-[13px] font-semibold text-fg">{t.title}</div>
                  <div className="mt-2 flex items-center justify-between">
                    <ColorDot color={t.categoryColor} label={t.categoryName} />
                    {t.assignee ? <Avatar name={t.assignee.fullName} size={22} /> : <span className="text-[11px] muted">—</span>}
                  </div>
                  {t.isOverdue && <div className="mt-2 text-[11px] font-semibold text-danger-fg">SLA aşıldı</div>}
                </button>
              ))}
              {col.length === 0 && <div className="px-2 py-6 text-center text-xs muted">Talep yok</div>}
            </div>
          </div>
        )
      })}
    </div>
  )
}
