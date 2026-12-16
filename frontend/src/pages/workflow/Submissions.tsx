import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Avatar, Badge, EmptyState, PageHeader, Pagination, QueryState, SearchInput, Tabs } from '@/components/ui'
import { toneColor } from '@/lib/format'
import { api } from '@/lib/api'
import { fmt, submissionMeta } from '@/lib/format'
import { DynamicIcon } from '@/lib/icon'
import type { Paged, SubmissionListItem, SubmissionStatus } from '@/lib/types'
import { cn, tint } from '@/lib/utils'
import { useCan } from '@/store/auth'

export default function Submissions({ mode }: { mode: 'requests' | 'approvals' }) {
  const { can } = useCan()
  const [scope, setScope] = useState(mode === 'requests' ? 'mine' : 'approvals')
  const [status, setStatus] = useState<SubmissionStatus | ''>('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const params = { scope, status: status || undefined, search: search || undefined, page, pageSize: 15 }
  const q = useQuery({ queryKey: ['submissions', params], queryFn: () => api.get<Paged<SubmissionListItem>>('/submissions', params), placeholderData: keepPreviousData })
  const tabs = mode === 'requests'
    ? [{ value: 'mine', label: 'Başvurularım' }]
    : [{ value: 'approvals', label: 'Onayımı bekleyenler' }, { value: 'assigned', label: 'Tamamlanacaklar' }, { value: 'history', label: 'Karar verdiklerim' }, ...(can('submissions.view_all') ? [{ value: 'all', label: 'Tüm başvurular' }] : [{ value: 'all', label: 'Birimimin başvuruları' }])]

  return (
    <div>
      <PageHeader eyebrow="İş akışları" title={mode === 'requests' ? 'Başvurularım' : 'Onaylarım'}
        description={mode === 'requests' ? 'Oluşturduğunuz form başvuruları ve onay durumları.' : 'Onayınızı bekleyen ve sorumlu olduğunuz başvurular.'}
        actions={mode === 'requests' && <Link to="/apps" className="btn-primary">Yeni başvuru</Link>} />
      <div className="mb-5 flex flex-col gap-3 xl:flex-row xl:items-center">
        {tabs.length > 1 && <Tabs value={scope} onChange={(v) => { setScope(v); setPage(1) }} tabs={tabs} />}
        <div className="flex flex-col gap-2 sm:flex-row xl:ml-auto">
          <SearchInput className="sm:w-80" value={search} onChange={(v) => { setSearch(v); setPage(1) }} placeholder="No, form, kişi veya özet…" />
          <select className="input !rounded-full sm:w-48" value={status} onChange={(e) => { setStatus(e.target.value as SubmissionStatus); setPage(1) }} aria-label="Durum">
            <option value="">Tüm durumlar</option>{(Object.keys(submissionMeta) as SubmissionStatus[]).map((s) => <option key={s} value={s}>{submissionMeta[s].label}</option>)}
          </select>
        </div>
      </div>
      <QueryState query={q} empty={(d) => d.items.length === 0 && <div className="card"><EmptyState title={scope === 'approvals' ? 'Onayınızı bekleyen başvuru yok' : 'Başvuru bulunamadı'} description={scope === 'approvals' ? 'Her şey güncel görünüyor.' : undefined} /></div>}>
        {(d) => (
          <div>
            <ul className="stagger space-y-2.5">
              {d.items.map((s) => (
                <li key={s.id}>
                  <Link to={`/submissions/${s.id}`} className="strip flex-wrap" style={{ '--strip': toneColor[submissionMeta[s.status].tone] } as React.CSSProperties}>
                    <span className="grid h-11 w-11 shrink-0 place-items-center rounded-2xl" style={{ background: tint(s.color, 0.16), color: s.color }}><DynamicIcon name={s.icon} className="h-5 w-5" /></span>
                    <span className="min-w-0 flex-[2_1_14rem]">
                      <span className="flex flex-wrap items-center gap-x-2"><span className="font-display font-semibold">{s.formName}</span><span className="text-xs font-bold text-primary">{s.number}</span></span>
                      <span className="block truncate text-xs muted">{s.summary ?? '—'}{s.amount != null && ` · ${fmt.money(s.amount)}`}</span>
                    </span>
                    <span className="flex min-w-0 flex-[1_1_10rem] items-center gap-2.5">
                      <Avatar name={s.submitter.fullName} size={30} />
                      <span className="min-w-0"><span className="block truncate text-[13px] font-semibold">{s.submitter.fullName}</span><span className="block truncate text-[11px] muted">{s.departmentName}</span></span>
                    </span>
                    <span className="min-w-0 flex-[1_1_10rem]">
                      {s.status === 'Pending' ? <>
                        <span aria-hidden className="mb-1 flex gap-1">{Array.from({ length: s.stepCount }, (_, i) => <i key={i} className={cn('h-1.5 flex-1 rounded-full', i < s.currentStep ? 'bg-teal' : i === s.currentStep ? 'bg-amber' : 'bg-canvas-2')} />)}</span>
                        <span className="block truncate text-xs"><b>{s.currentStepName}</b> <span className="muted">{s.currentStep + 1}/{s.stepCount}</span></span>
                      </> : <span className="text-xs muted">—</span>}
                    </span>
                    <span className="ml-auto flex flex-col items-end gap-1"><Badge tone={submissionMeta[s.status].tone} dot>{submissionMeta[s.status].label}</Badge><span className="text-[11px] muted">{fmt.relative(s.updatedAt)}</span></span>
                  </Link>
                </li>
              ))}
            </ul>
            <div className="card mt-4 [&>div]:border-0"><Pagination page={d.page} totalPages={d.totalPages} total={d.totalCount} onPage={setPage} /></div>
          </div>
        )}
      </QueryState>
    </div>
  )
}
