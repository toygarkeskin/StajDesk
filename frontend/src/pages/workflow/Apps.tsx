import { useQuery } from '@tanstack/react-query'
import { ArrowRight, Blocks } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { EmptyState, PageHeader, QueryState, SearchInput, Skeleton } from '@/components/ui'
import { api } from '@/lib/api'
import { DynamicIcon } from '@/lib/icon'
import type { AppEntry } from '@/lib/types'
import { cn, tint } from '@/lib/utils'

export default function Apps() {
  const q = useQuery({ queryKey: ['apps'], queryFn: () => api.get<AppEntry[]>('/apps'), staleTime: 60_000 })
  const [search, setSearch] = useState('')
  const [module, setModule] = useState<string | null>(null)
  const modules = useMemo(() => [...new Set(q.data?.map((a) => a.module) ?? [])], [q.data])
  const filtered = useMemo(() => {
    const t = search.toLocaleLowerCase('tr-TR')
    return (q.data ?? []).filter((a) => (!module || a.module === module) && (!t || a.name.toLocaleLowerCase('tr-TR').includes(t) || a.module.toLocaleLowerCase('tr-TR').includes(t) || a.description?.toLocaleLowerCase('tr-TR').includes(t)))
  }, [q.data, search, module])
  const grouped = useMemo(() => modules.map((m) => ({ module: m, apps: filtered.filter((a) => a.module === m) })).filter((g) => g.apps.length), [modules, filtered])

  const moduleButton = (label: string, on: boolean, count: number, click: () => void) => (
    <button key={label} onClick={click} aria-pressed={on} className={cn('flex shrink-0 cursor-pointer items-center justify-between gap-3 rounded-full px-4 py-2 text-left text-[13px] font-semibold transition-all', on ? 'bg-primary text-on-primary' : 'text-muted hover:bg-surface hover:text-fg xl:hover:pl-5')}>
      <span className="truncate">{label}</span><span className={cn('rounded-md px-1.5 text-[11px]', on ? 'bg-amber text-[#17243b]' : 'bg-canvas-2')}>{count}</span>
    </button>
  )

  return (
    <div>
      <PageHeader eyebrow="Süreç kataloğu" title="Uygulama Merkezi" description="Departman uygulamaları ve kurumsal modüller. Formlar ilgili birime ve onay akışına otomatik yönlendirilir."
        actions={<SearchInput className="w-full sm:w-96" value={search} onChange={setSearch} placeholder="Uygulama ara (izin, masraf, donanım…)" />} />
      <div className="grid gap-6 xl:grid-cols-[240px_1fr] xl:items-start">
        <div className="flex gap-1 overflow-x-auto no-scrollbar xl:sticky xl:top-24 xl:flex-col" role="group" aria-label="Modül">
          {moduleButton('Tümü', !module, q.data?.length ?? 0, () => setModule(null))}
          {modules.map((m) => moduleButton(m, module === m, q.data?.filter((a) => a.module === m).length ?? 0, () => setModule(m === module ? null : m)))}
        </div>
        <QueryState query={q} skeleton={<div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">{Array.from({ length: 9 }).map((_, i) => <Skeleton key={i} className="h-36" />)}</div>}
          empty={() => grouped.length === 0 && <div className="card"><EmptyState icon={<Blocks className="h-5 w-5" />} title="Uygulama bulunamadı" description="Arama ifadesini değiştirmeyi deneyin." /></div>}>
          {() => (
            <div className="space-y-10">
              {grouped.map((g) => (
                <section key={g.module} data-reveal>
                  <h2 className="mb-4 flex items-baseline gap-3 text-xl font-bold">{g.module}<span className="text-sm font-semibold text-primary">{String(g.apps.length).padStart(2, '0')}</span><span aria-hidden className="h-px flex-1 self-center bg-line" /></h2>
                  <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-4">
                    {g.apps.map((a) => (
                      <Link key={a.key} to={a.route} className="card card-hover group relative flex flex-col overflow-hidden !rounded-[24px_24px_24px_8px] p-5">
                        <span aria-hidden className="absolute -top-8 -right-8 h-24 w-24 rounded-full transition-transform duration-500 group-hover:scale-[2.2]" style={{ background: tint(a.color, 0.09) }} />
                        <span className="relative flex items-center justify-between">
                          <span className="grid h-12 w-12 place-items-center rounded-2xl" style={{ background: tint(a.color, 0.16), color: a.color }}><DynamicIcon name={a.icon} className="h-6 w-6" /></span>
                          {a.badge > 0 && <span className="animate-pop rounded-md bg-amber px-2 py-0.5 text-[11px] font-bold text-[#17243b]" title="Onayınızı bekleyen başvuru">{a.badge}</span>}
                        </span>
                        <span className="relative mt-4 flex items-center gap-2"><span className="truncate font-display text-base font-semibold">{a.name}</span>{a.kind === 'module' && <span className="chip bg-canvas-2 muted">Modül</span>}</span>
                        <span className="relative mt-1 line-clamp-2 flex-1 text-xs leading-5 muted">{a.description}</span>
                        <span className="relative mt-3 inline-flex items-center gap-1 text-xs font-bold text-primary opacity-70 transition-all group-hover:gap-2 group-hover:opacity-100">Aç <ArrowRight className="h-3.5 w-3.5" /></span>
                      </Link>
                    ))}
                  </div>
                </section>
              ))}
            </div>
          )}
        </QueryState>
      </div>
    </div>
  )
}
