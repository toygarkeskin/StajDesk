import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlertTriangle, Bell, CheckCheck, CheckCircle2, ClipboardCheck, Info, LifeBuoy, MessageSquare, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { EmptyState, PageHeader, QueryState, Tabs } from '@/components/ui'
import { api } from '@/lib/api'
import { fmt } from '@/lib/format'
import { usePollInterval } from '@/lib/realtime'
import type { NotificationItem } from '@/lib/types'
import { cn } from '@/lib/utils'

const icons: Record<string, { icon: typeof Info; cls: string }> = {
  ticket: { icon: LifeBuoy, cls: 'bg-primary/12 text-primary' },
  approval: { icon: ClipboardCheck, cls: 'bg-amber/18 text-amber-fg' },
  success: { icon: CheckCircle2, cls: 'bg-teal/15 text-teal-fg' },
  warning: { icon: AlertTriangle, cls: 'bg-danger/12 text-danger-fg' },
  message: { icon: MessageSquare, cls: 'bg-primary/12 text-primary' },
  account: { icon: UserPlus, cls: 'bg-teal/15 text-teal-fg' },
  info: { icon: Info, cls: 'bg-canvas-2 text-muted' },
}

export default function Notifications() {
  const [tab, setTab] = useState<'all' | 'unread'>('all')
  const qc = useQueryClient()
  const nav = useNavigate()
  const poll = usePollInterval(20000)
  const q = useQuery({ queryKey: ['notifications', tab], queryFn: () => api.get<NotificationItem[]>('/notifications', { unreadOnly: tab === 'unread', take: 100 }), refetchInterval: poll })
  const refresh = () => { qc.invalidateQueries({ queryKey: ['notifications'] }); qc.invalidateQueries({ queryKey: ['notif-count'] }) }
  const readAll = useMutation({ mutationFn: () => api.post('/notifications/read-all'), onSuccess: refresh })
  const open = async (n: NotificationItem) => { if (!n.isRead) { await api.post(`/notifications/${n.id}/read`).then(refresh).catch(() => {}) } if (n.link) nav(n.link) }
  return (
    <div className="max-w-3xl">
      <PageHeader eyebrow="Gelen kutusu" title="Bildirim Merkezi" description="Talep, onay, hesap ve iletişim bildirimleriniz. Bildirimler arka plan servisi (Worker) tarafından oluşturulur." actions={<button className="btn-secondary" onClick={() => readAll.mutate()}><CheckCheck className="h-4 w-4" /> Tümünü okundu yap</button>} />
      <Tabs className="mb-4" value={tab} onChange={setTab} tabs={[{ value: 'all', label: 'Tümü' }, { value: 'unread', label: 'Okunmamış' }]} />
      <QueryState query={q} empty={(d) => d.length === 0 && <div className="card"><EmptyState icon={<Bell className="h-5 w-5" />} title={tab === 'unread' ? 'Okunmamış bildiriminiz yok' : 'Bildiriminiz yok'} /></div>}>
        {(list) => (
          <div className="stagger space-y-2">
            {list.map((n) => {
              const m = icons[n.kind] ?? icons.info
              return (
                <button key={n.id} onClick={() => open(n)} data-reveal className={cn('flex w-full cursor-pointer gap-4 rounded-[20px] px-4 py-4 text-left transition-transform hover:translate-x-1', n.isRead ? 'card-flat' : 'card border-l-4 !border-l-primary')}>
                  <span className={cn('grid h-9 w-9 shrink-0 place-items-center rounded-xl', m.cls)}><m.icon className="h-4 w-4" /></span>
                  <span className="min-w-0 flex-1">
                    <span className="flex items-center justify-between gap-3"><span className={cn('text-sm', n.isRead ? 'font-medium' : 'font-semibold text-fg')}>{n.title}</span><span className="shrink-0 text-xs muted">{fmt.relative(n.createdAt)}</span></span>
                    <span className="mt-0.5 block text-sm muted">{n.message}</span>
                  </span>
                  {!n.isRead && <span className="mt-2 h-2 w-2 shrink-0 rounded-full bg-primary" />}
                </button>
              )
            })}
          </div>
        )}
      </QueryState>
    </div>
  )
}
