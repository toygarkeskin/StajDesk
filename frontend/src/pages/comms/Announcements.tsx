import { useQuery } from '@tanstack/react-query'
import { Megaphone, Newspaper, Pin } from 'lucide-react'
import { useState } from 'react'
import ReactMarkdown from 'react-markdown'
import { Link } from 'react-router-dom'
import { Avatar, Badge, EmptyState, Modal, PageHeader, QueryState, Tabs } from '@/components/ui'
import { api } from '@/lib/api'
import { fmt } from '@/lib/format'
import type { Announcement, AnnouncementKind } from '@/lib/types'
import { useCan } from '@/store/auth'
import { cn } from '@/lib/utils'

export default function Announcements() {
  const [kind, setKind] = useState<AnnouncementKind | 'all'>('all')
  const [open, setOpen] = useState<Announcement | null>(null)
  const { can } = useCan()
  const q = useQuery({ queryKey: ['announcements', kind], queryFn: () => api.get<Announcement[]>('/announcements', { kind: kind === 'all' ? undefined : kind, take: 50 }) })
  return (
    <div className="max-w-6xl">
      <PageHeader eyebrow="Gündem" title="Duyurular & Haberler" description="Kurum içi duyurular ve şirket haberleri." actions={can('content.manage') && <Link to="/admin/content" className="btn-secondary">İçerik yönetimi</Link>} />
      <Tabs className="mb-5" value={kind} onChange={setKind} tabs={[{ value: 'all', label: 'Tümü' }, { value: 'Announcement', label: 'Duyurular' }, { value: 'News', label: 'Haberler' }]} />
      <QueryState query={q} empty={(d) => d.length === 0 && <div className="card"><EmptyState title="Yayında içerik yok" /></div>}>
        {(list) => (
          <div className="stagger grid gap-x-8 md:grid-cols-2">
            {list.map((a, i) => (
              <button key={a.id} onClick={() => setOpen(a)} data-reveal className={cn('group cursor-pointer text-left', i === 0 ? 'card-ink mb-6 !rounded-[28px] p-7 md:col-span-2 md:p-10' : 'border-t-2 border-line py-5 transition-colors hover:border-primary')}>
                <span className="relative z-10 block">
                  <span className="flex flex-wrap items-center gap-2">
                    <span className={cn('inline-flex items-center gap-1.5 text-[11px] font-bold tracking-[0.16em] uppercase', i === 0 ? 'text-amber' : 'text-primary')}>{a.kind === 'News' ? <Newspaper className="h-3.5 w-3.5" /> : <Megaphone className="h-3.5 w-3.5" />}{a.kind === 'News' ? 'Haber' : 'Duyuru'}</span>
                    {a.isPinned && <Badge tone="brand"><Pin className="h-3 w-3" /> Sabit</Badge>}{a.department && <Badge tone="violet">{a.department.name}</Badge>}
                    <span className={cn('text-xs', i === 0 ? 'text-white/60' : 'muted')}>{fmt.relative(a.publishAt)}</span>
                  </span>
                  <span className={cn('mt-3 block font-display leading-snug font-bold', i === 0 ? 'max-w-3xl text-2xl text-white md:text-4xl' : 'text-lg text-fg group-hover:text-primary')}>{a.title}</span>
                  <span className={cn('mt-2 block text-sm', i === 0 ? 'max-w-2xl text-white/70' : 'muted')}>{a.summary}</span>
                </span>
              </button>
            ))}
          </div>
        )}
      </QueryState>
      <Modal open={!!open} onClose={() => setOpen(null)} title={open?.title} size="lg">
        {open && <><div className="mb-4 flex items-center gap-2 text-xs muted"><Avatar name={open.author.fullName} size={22} />{open.author.fullName} · {fmt.dateTime(open.publishAt)}</div><div className="prose-sd"><ReactMarkdown>{open.body}</ReactMarkdown></div></>}
      </Modal>
    </div>
  )
}
