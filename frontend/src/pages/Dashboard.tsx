import { useQuery } from '@tanstack/react-query'
import { AlarmClock, ArrowUpRight, Blocks, Cake, CalendarRange, Headset, Inbox, Medal, MonitorSmartphone, Newspaper, Phone, Pin, Plus, ShieldAlert, SquareKanban, Stamp, Send, Ticket, TreePalm, UserRoundPlus, UserRoundX, UsersRound } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { BalancedGrid } from '@/components/BalancedGrid'
import { DonutChart, TrendChart } from '@/components/charts'
import { Avatar, Badge, Card, EmptyState, ErrorState, MetricStrip, Skeleton, StatCard } from '@/components/ui'
import { api } from '@/lib/api'
import { fmt, priorityMeta, statusMeta, taskStatusMeta } from '@/lib/format'
import { CountUp } from '@/components/CountUp'
import type { Dashboard as D } from '@/lib/types'
import { newYearOf, useNewYear } from '@/lib/seasonal'
import { cn } from '@/lib/utils'
import { useAuth } from '@/store/auth'

function greeting() {
  const h = new Date().getHours()
  return h < 6 ? 'İyi geceler' : h < 12 ? 'Günaydın' : h < 18 ? 'İyi günler' : 'İyi akşamlar'
}

const more = (to: string, label: string) => <Link to={to} className="link inline-flex items-center gap-1">{label}<ArrowUpRight className="h-3.5 w-3.5" /></Link>

/** İzin bakiyesi halkası: kalan / toplam */
function Ring({ value, total, children }: { value: number; total: number; children: ReactNode }) {
  const pct = total ? Math.max(0, Math.min(1, value / total)) : 0
  return (
    <div className="relative h-36 w-36 shrink-0">
      <svg viewBox="0 0 120 120" className="h-full w-full -rotate-90" aria-hidden>
        <circle cx="60" cy="60" r="50" fill="none" stroke="rgb(255 255 255 / 0.12)" strokeWidth="11" />
        <circle cx="60" cy="60" r="50" fill="none" stroke="#53d9bd" strokeWidth="11" strokeLinecap="round" pathLength="100" strokeDasharray={`${pct * 100} 100`} className="transition-[stroke-dasharray] duration-1000" />
      </svg>
      <div className="absolute inset-0 grid place-items-center text-center">{children}</div>
    </div>
  )
}

export default function Dashboard() {
  const user = useAuth((s) => s.user)!
  const nav = useNavigate()
  const newYear = useNewYear()
  const q = useQuery({ queryKey: ['dashboard'], queryFn: () => api.get<D>('/dashboard'), refetchInterval: 60_000 })

  if (q.isLoading)
    return (
      <div className="space-y-5">
        <Skeleton className="h-56 rounded-[28px]" />
        <div className="flex flex-wrap gap-4 [&>*]:min-w-0 [&>*]:flex-[1_1_15rem]">{[0, 1, 2].map((i) => <Skeleton key={i} className="h-32" />)}</div>
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3 2xl:grid-cols-4"><Skeleton className="h-80 md:col-span-2" /><Skeleton className="h-80" /><Skeleton className="h-80" /></div>
      </div>
    )
  if (q.error || !q.data) return <ErrorState error={q.error} onRetry={q.refetch} />
  const d = q.data
  const leaveTotal = d.leave.entitled + d.leave.carriedOver
  const quick = [
    { to: '/tickets/new', label: 'Destek talebi', icon: Plus, main: true },
    { to: '/apps/leave', label: 'İzin talebi', icon: TreePalm },
    { to: '/apps', label: 'Uygulamalar', icon: Blocks },
    ...(!d.inventory ? [{ to: '/inventory', label: 'Zimmetim', icon: MonitorSmartphone }] : []),
  ]

  return (
    <div className="space-y-5">
      {/* Karşılama ve izin bakiyesi */}
      <section className="card-ink relative overflow-hidden p-6 sm:p-8">
        <div aria-hidden className="pointer-events-none absolute inset-0">
          <div className="dot-grid absolute inset-y-0 right-0 w-1/2 text-white/40 [mask-image:linear-gradient(90deg,transparent,#000)]" />
          <div className="float-a absolute -top-16 left-[46%] hidden h-40 w-40 rounded-[44px_44px_44px_10px] bg-[#5b5ce2]/45 md:block" />
        </div>
        <div className="relative flex flex-col gap-7 xl:flex-row xl:items-center xl:justify-between">
          <div className="min-w-0">
            <div className="flex items-center gap-3">
              <Avatar name={d.profile.fullName} size={52} className="!ring-white/20" />
              <p className="text-sm muted">{greeting()},<span className="block text-xs">{d.profile.jobTitle} · {d.profile.department}{d.profile.manager && <> · Yönetici: {d.profile.manager}</>}</span></p>
            </div>
            {newYear && <p className="mt-5 -mb-2 font-display text-sm font-semibold text-amber">Mutlu yıllar! {newYearOf()} sağlık ve huzur getirsin.</p>}
            <h1 className="mt-5 text-[34px] leading-[1.04] font-bold break-words sm:text-5xl">{user.firstName} {user.lastName}</h1>
            <div className="stagger mt-6 flex flex-wrap gap-2">
              {quick.map((a) => (
                <Link key={a.to} to={a.to} className={cn('btn', a.main ? 'bg-[#ffb45b] text-[#17243b] hover:brightness-105' : 'bg-white/10 text-white hover:bg-white/18')}>
                  <a.icon className="h-4 w-4" /> {a.label}
                </Link>
              ))}
            </div>
          </div>
          <div className="flex flex-wrap items-center gap-5 rounded-[24px] bg-white/7 p-5 xl:shrink-0">
            <Ring value={d.leave.remaining} total={leaveTotal}>
              <div><div className="font-display text-3xl font-bold text-white"><CountUp value={d.leave.remaining} digits={1} /></div><div className="text-[11px] muted">/ {fmt.number(leaveTotal, 1)} gün</div></div>
            </Ring>
            <div>
              <div className="font-display text-base font-semibold text-white">Yıllık izin bakiyesi</div>
              <div className="mt-2 text-sm muted">Kullanılan <b className="text-white">{fmt.number(d.leave.used, 1)}</b></div>
              <div className="text-sm muted">Onay bekleyen <b className="text-[#ffb45b]">{fmt.number(d.leave.pending, 1)}</b></div>
            </div>
          </div>
        </div>
      </section>

      {/* Kişisel özet */}
      <div className="stagger flex flex-wrap gap-4 [&>*]:min-w-0 [&>*]:flex-[1_1_15rem]">
        <StatCard label="Açık taleplerim" value={d.myOpenTickets} hint={d.myTicketsAwaitingConfirmation > 0 ? `${d.myTicketsAwaitingConfirmation} talep onayınızı bekliyor` : 'Destek talepleriniz'} icon={<Ticket className="h-4 w-4" />} tone="blue" onClick={() => nav('/tickets?scope=mine')} />
        <StatCard label="Onayımı bekleyenler" value={d.approvalsPending} hint={d.assignedToComplete > 0 ? `${d.assignedToComplete} başvuru tamamlanmayı bekliyor` : 'Form ve iş akışı onayları'} icon={<Stamp className="h-4 w-4" />} tone={d.approvalsPending > 0 ? 'amber' : 'gray'} onClick={() => nav('/approvals')} />
        <StatCard label="Bekleyen başvurularım" value={d.myPendingRequests} hint="İzin, masraf, talep formları" icon={<Send className="h-4 w-4" />} tone="violet" onClick={() => nav('/requests')} />
      </div>

      {/* Yetkiye göre operasyon şeridi */}
      {d.support && (
        <MetricStrip items={[
          { label: 'Kuyruktaki açık talepler', value: d.support.queueOpen, tone: 'brand', hint: <span className="inline-flex items-center gap-1"><Inbox className="h-3.5 w-3.5" /> Destek kuyruğu</span>, onClick: () => nav('/tickets?scope=active') },
          { label: 'Atanmamış', value: d.support.unassigned, tone: 'amber', hint: <span className="inline-flex items-center gap-1"><UserRoundX className="h-3.5 w-3.5" /> Sahipsiz</span>, onClick: () => nav('/tickets?scope=unassigned') },
          { label: 'SLA aşımı', value: d.support.overdue, tone: 'red', hint: <span className="inline-flex items-center gap-1"><AlarmClock className="h-3.5 w-3.5" /> Süresi geçen</span>, onClick: () => nav('/tickets?scope=overdue') },
          { label: 'Bana atanan', value: d.support.assignedToMe, tone: 'violet', hint: <span className="inline-flex items-center gap-1"><Headset className="h-3.5 w-3.5" /> Sizde</span>, onClick: () => nav('/tickets?scope=assigned') },
          { label: 'Gruplarımın talepleri', value: d.support.myGroups, tone: 'cyan', hint: <span className="inline-flex items-center gap-1"><UsersRound className="h-3.5 w-3.5" /> Ekip kuyruğu</span>, onClick: () => nav('/tickets?scope=mygroups') },
        ]} />
      )}

      <BalancedGrid>
        {d.ticketStats && (
          <Card reveal span={2} title="Talep eğilimi (son 14 gün)" actions={<span className="text-xs muted">{d.ticketStats.scope}</span>}>
            <div className="mb-4 flex flex-wrap items-end gap-x-8 gap-y-3">
              <div><div className="text-xs muted">SLA uyumu</div><div className="font-display text-3xl font-bold">%<CountUp value={d.ticketStats.slaCompliance} /></div></div>
              <div><div className="text-xs muted">Ort. çözüm süresi</div><div className="font-display text-3xl font-bold">{fmt.hours(d.ticketStats.avgResolutionHours)}</div></div>
              <div className="ml-auto flex gap-4 text-xs font-semibold muted">
                <span className="flex items-center gap-1.5"><i className="h-2 w-4 rounded-full bg-primary" /> Oluşturulan</span>
                <span className="flex items-center gap-1.5"><i className="h-2 w-4 rounded-full bg-teal" /> Çözülen</span>
              </div>
            </div>
            <TrendChart data={d.ticketStats.trend} height={230} />
          </Card>
        )}
        {d.ticketStats && (
          <Card reveal title="Durum dağılımı" bodyClass="flex items-center p-5"><div className="w-full"><DonutChart data={d.ticketStats.byStatus.map((s) => ({ ...s, color: ({ Open: '#2f8fd8', InProgress: '#8b6cf0', Pending: '#ffb45b', Resolved: '#19a88c', Closed: '#8e97aa' } as Record<string, string>)[s.key] }))} height={150} /></div></Card>
        )}

        <Card reveal span={2} title="Son talepler" actions={more('/tickets', 'Tümü')} bodyClass="p-3">
          {d.recentTickets.length === 0 ? (
            <EmptyState icon={<Ticket className="h-5 w-5" />} title="Henüz talebiniz yok" description="Bir sorun yaşadığınızda destek ekibine talep açabilirsiniz." action={<Link className="btn-primary" to="/tickets/new">Talep aç</Link>} />
          ) : (
            <ul className="space-y-1">
              {d.recentTickets.map((t) => (
                <li key={t.id}>
                  <Link to={`/tickets/${t.id}`} className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-2xl px-3 py-2.5 transition-all hover:bg-primary/7 hover:pl-4">
                    <span className="grid h-9 w-12 shrink-0 place-items-center rounded-xl bg-canvas-2 font-display text-xs font-bold muted">#{t.id}</span>
                    <span className="min-w-0 flex-[1_1_12rem]">
                      <span className="block truncate font-semibold">{t.title}</span>
                      <span className="block truncate text-xs muted">{t.requester.fullName} · {t.categoryName} · {fmt.relative(t.updatedAt)}</span>
                    </span>
                    {t.isOverdue && <Badge tone="red">SLA</Badge>}
                    <Badge tone={priorityMeta[t.priority].tone}>{priorityMeta[t.priority].label}</Badge>
                    <Badge tone={statusMeta[t.status].tone} dot>{statusMeta[t.status].label}</Badge>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </Card>

        <Card reveal title="Duyurular" actions={more('/announcements', 'Tümü')} bodyClass="px-5 py-3">
          {d.announcements.length === 0 ? <EmptyState icon={<Newspaper className="h-5 w-5" />} title="Duyuru yok" /> : (
            <ul>
              {d.announcements.map((a, i) => (
                <li key={a.id} className="border-t border-line py-3 first:border-0">
                  <div className="text-[10.5px] font-bold tracking-[0.14em] text-primary uppercase">{a.kind === 'News' ? 'Haber' : 'Duyuru'} · {fmt.relative(a.publishAt)}</div>
                  <div className="mt-1 flex items-start gap-2">{a.isPinned && <Pin className="mt-1 h-3.5 w-3.5 shrink-0 text-amber-fg" />}<span className={cn('font-display font-semibold', i === 0 ? 'text-lg leading-snug' : 'text-sm')}>{a.title}</span></div>
                  <p className="mt-1 line-clamp-2 text-xs muted">{a.summary}</p>
                </li>
              ))}
            </ul>
          )}
        </Card>

        <Card reveal title="Görevlerim" actions={more('/tasks', 'Panoya git')} bodyClass="p-3">
          {d.tasks.length === 0 ? <EmptyState icon={<SquareKanban className="h-5 w-5" />} title="Açık göreviniz yok" /> : (
            <ul className="space-y-1.5">
              {d.tasks.map((t) => (
                <li key={t.id} className="flex items-center gap-3 rounded-2xl bg-canvas-2/70 px-3 py-2.5">
                  <span aria-hidden className={cn('h-4 w-4 shrink-0 rounded-md border-2', t.isOverdue ? 'border-danger bg-danger/20' : 'border-muted/50')} />
                  <span className="min-w-0 flex-1"><span className="block truncate text-sm font-semibold">{t.title}</span><span className={cn('block text-xs', t.isOverdue ? 'text-danger-fg' : 'muted')}>{t.projectName ?? 'Kişisel'} · {t.dueDate ? fmt.date(t.dueDate) : 'Tarihsiz'}</span></span>
                  <Badge tone={taskStatusMeta[t.status].tone}>{taskStatusMeta[t.status].label}</Badge>
                </li>
              ))}
            </ul>
          )}
        </Card>

        {d.team && (
          <Card reveal title="Ekibim" className="card-tint">
            <dl className="grid grid-cols-3 gap-2">
              {([['Bağlı çalışan', d.team.teamSize], ['Bugün izinde', d.team.onLeaveToday], ['Onay bekleyen', d.team.pendingApprovals]] as const).map(([l, v]) => (
                <div key={l} className="flex flex-col-reverse"><dt className="text-xs muted">{l}</dt><dd className="font-display text-3xl font-bold"><CountUp value={v} /></dd></div>
              ))}
            </dl>
            {d.team.onLeave.length > 0 && <div className="mt-4 flex -space-x-2">{d.team.onLeave.map((u) => <Avatar key={u.id} name={u.fullName} size={32} />)}</div>}
          </Card>
        )}
        {d.admin && (
          <Card reveal title="Hesap yönetimi">
            <div className="space-y-2 text-sm">
              <Link to="/admin/account-requests" className="flex items-center justify-between gap-2 rounded-2xl bg-amber/14 px-3 py-2.5 font-semibold hover:bg-amber/25"><span className="flex items-center gap-2"><UserRoundPlus className="h-4 w-4 text-amber-fg" /> Bekleyen hesap talepleri</span><Badge tone={d.admin.pendingAccountRequests ? 'amber' : 'gray'}>{d.admin.pendingAccountRequests}</Badge></Link>
              <div className="flex items-center justify-between gap-2 px-3 py-2"><span className="flex items-center gap-2"><ShieldAlert className="h-4 w-4 muted" /> İlk parolasını belirlemeyen</span><b>{d.admin.mustChangePassword}</b></div>
              <div className="flex items-center justify-between gap-2 px-3 py-2"><span className="flex items-center gap-2"><UsersRound className="h-4 w-4 muted" /> Aktif / pasif kullanıcı</span><b>{d.admin.activeUsers} / {d.admin.inactiveUsers}</b></div>
            </div>
          </Card>
        )}
        {d.inventory && (
          <Card reveal title="Envanter özeti" actions={more('/inventory', 'Envanter')}>
            <div className="grid grid-cols-2 gap-px overflow-hidden rounded-2xl bg-line">
              {[['Toplam', d.inventory.total], ['Kullanımda', d.inventory.inUse], ['Stokta', d.inventory.inStock], ['Serviste', d.inventory.inRepair]].map(([l, v]) => (
                <div key={l} className="bg-surface p-3"><div className="text-xs muted">{l}</div><div className="font-display text-2xl font-bold"><CountUp value={v as number} /></div></div>
              ))}
            </div>
            <div className="mt-3 space-y-1.5 text-xs">
              <div className="flex justify-between gap-2"><span className="muted">90 gün içinde garantisi bitecek</span><b className="text-amber-fg">{d.inventory.warrantyExpiring}</b></div>
              <div className="flex justify-between gap-2"><span className="muted">60 gün içinde süresi dolacak lisans</span><b className="text-amber-fg">{d.inventory.licensesExpiring}</b></div>
            </div>
          </Card>
        )}
        <Card reveal title="Yaklaşan etkinlikler" actions={more('/events', 'Tümü')}>
          {d.events.length === 0 ? <EmptyState icon={<CalendarRange className="h-5 w-5" />} title="Yaklaşan etkinlik yok" /> : (
            <ol className="relative ml-1.5 border-l-2 border-line">
              {d.events.map((e) => (
                <li key={e.id} className="relative pb-4 pl-5 last:pb-0">
                  <span aria-hidden className="absolute top-1.5 -left-[7px] h-3 w-3 rotate-45 rounded-[3px] border-2 border-primary bg-surface" />
                  <div className="text-xs font-bold text-primary">{fmt.dayMonth(e.startsAt)} · {fmt.time(e.startsAt)}</div>
                  <div className="truncate text-sm font-semibold">{e.title}</div>
                  <div className="truncate text-xs muted">{e.location}</div>
                </li>
              ))}
            </ol>
          )}
        </Card>
        <Card reveal title="Doğum günleri">
          {d.birthdays.length === 0 ? <EmptyState icon={<Cake className="h-5 w-5" />} title="Bu hafta doğum günü yok" /> : (
            <ul className="flex flex-wrap gap-2">
              {d.birthdays.slice(0, 6).map((b) => (
                <li key={b.id} className={cn('flex min-w-0 flex-[1_1_13rem] items-center gap-2.5 rounded-full py-1.5 pr-3 pl-1.5', b.isToday ? 'bg-amber/20' : 'bg-canvas-2')}>
                  <Avatar name={b.fullName} size={32} />
                  <div className="min-w-0 flex-1"><div className="truncate text-sm font-semibold">{b.fullName}</div><div className="truncate text-[11px] muted">{b.department}</div></div>
                  <span className={cn('text-xs font-bold', b.isToday ? 'text-amber-fg' : 'muted')}>{b.isToday ? 'Bugün' : `${b.day}.${String(b.month).padStart(2, '0')}`}</span>
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card reveal title="Çalışan başarıları" actions={more('/achievements', 'Tümü')}>
          {d.achievements.length === 0 ? <EmptyState icon={<Medal className="h-5 w-5" />} title="Henüz kayıt yok" /> : (
            <ul className="space-y-3">
              {d.achievements.map((a) => (
                <li key={a.id} className="flex items-center gap-3">
                  <span className="grid h-9 w-9 shrink-0 place-items-center rounded-full border-2 border-amber text-amber-fg"><Medal className="h-4 w-4" /></span>
                  <div className="min-w-0"><div className="truncate text-sm font-semibold">{a.user.fullName}</div><div className="truncate text-xs muted">{a.title}</div></div>
                </li>
              ))}
            </ul>
          )}
        </Card>
        {d.onCall.length > 0 && (
          <Card reveal title="Şu an nöbetçi">
            <ul className="space-y-2.5">
              {d.onCall.map((o) => (
                <li key={o.id} className="flex items-center gap-3">
                  <span className="relative"><Avatar name={o.user.fullName} size={36} /><span aria-hidden className="absolute -right-0.5 -bottom-0.5 h-3 w-3 rounded-full border-2 border-surface bg-teal" /></span>
                  <div className="min-w-0 flex-1"><div className="truncate text-sm font-semibold">{o.user.fullName}</div><div className="text-xs muted">{o.team}</div></div>
                  {o.phone && <a href={`tel:${o.phone.replace(/\s/g, '')}`} className="btn-secondary btn-sm"><Phone className="h-3.5 w-3.5" /> Ara</a>}
                </li>
              ))}
            </ul>
          </Card>
        )}
      </BalancedGrid>
    </div>
  )
}

