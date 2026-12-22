import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, Ban, Check, CheckCheck, Circle, Clock, MessageSquare, SkipForward, X } from 'lucide-react'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { Avatar, Badge, Card, DefinitionList, ErrorState, FileList, Skeleton, Spinner } from '@/components/ui'
import { useConfirm } from '@/components/confirm'
import { api, errorMessage } from '@/lib/api'
import { fmt, submissionMeta } from '@/lib/format'
import { DynamicIcon } from '@/lib/icon'
import type { SubmissionDetail as S } from '@/lib/types'
import { cn, tint } from '@/lib/utils'

const actionText: Record<string, string> = { Submitted: 'başvuruyu oluşturdu', Approved: 'onayladı', Rejected: 'reddetti', Commented: 'açıklama ekledi', Completed: 'tamamladı', Cancelled: 'iptal etti', Skipped: 'Adım otomatik geçildi' }

/** Onay akışının tek adımı: telefonda dikey, geniş ekranda yatay bağlanır. */
function FlowStep({ done, current, state, icon, title, sub }: { done?: boolean; current?: boolean; state: string; icon: React.ReactNode; title: string; sub: string }) {
  return (
    <li className="relative flex gap-3 pb-5 last:pb-0 md:min-w-40 md:flex-1 md:flex-col md:gap-2 md:pb-0">
      <span aria-hidden className={cn('absolute top-9 bottom-0 left-[17px] w-1 rounded-full md:top-4 md:right-2 md:bottom-auto md:left-11 md:h-1 md:w-auto', done ? 'bg-teal' : 'bg-canvas-2', 'in-last:hidden')} />
      <span className={cn('relative grid h-9 w-9 shrink-0 place-items-center rounded-[12px]', state)}>{icon}</span>
      <span className="min-w-0 pr-3">
        <span className={cn('block text-[13px] font-bold', current && 'text-amber-fg')}>{title}</span>
        <span className="line-clamp-2 text-[11px] muted">{sub}</span>
      </span>
    </li>
  )
}

export default function SubmissionDetail() {
  const { id } = useParams()
  const nav = useNavigate()
  const qc = useQueryClient()
  const confirm = useConfirm()
  const q = useQuery({ queryKey: ['submission', id], queryFn: () => api.get<S>(`/submissions/${id}`) })
  const [comment, setComment] = useState('')
  const act = useMutation({
    mutationFn: ({ action, comment }: { action: 'approve' | 'reject' | 'complete' | 'cancel' | 'comments'; comment?: string }) => api.send<S>('post', `/submissions/${id}/${action}`, { comment }),
    onSuccess: ({ data, message }) => {
      qc.setQueryData(['submission', id], data)
      qc.invalidateQueries({ queryKey: ['submissions'] })
      qc.invalidateQueries({ queryKey: ['approval-count'] })
      qc.invalidateQueries({ queryKey: ['dashboard'] })
      setComment('')
      toast.success(message ?? 'İşlem tamamlandı.')
    },
    onError: (e) => toast.error(errorMessage(e)),
  })

  if (q.isLoading) return <div className="grid gap-6 lg:grid-cols-3"><Skeleton className="h-96 lg:col-span-2" /><Skeleton className="h-96" /></div>
  if (q.error || !q.data) return <ErrorState error={q.error} onRetry={q.refetch} />
  const s = q.data

  const approve = async () => {
    const c = await confirm({ title: 'Başvuruyu onayla', message: `${s.number} numaralı ${s.form.name} başvurusunu onaylıyorsunuz.`, confirmText: 'Onayla', input: { label: 'Açıklama (isteğe bağlı)' } })
    if (c) act.mutate({ action: 'approve', comment: c === 'ok' ? undefined : c })
  }
  const reject = async () => {
    const c = await confirm({ title: 'Başvuruyu reddet', message: 'Ret gerekçesi başvuru sahibine iletilecektir.', confirmText: 'Reddet', danger: true, input: { label: 'Ret gerekçesi', required: true } })
    if (c) act.mutate({ action: 'reject', comment: c })
  }

  const cancel = async () => {
    const approved = s.status !== 'Pending'
    const c = await confirm(approved
      ? { title: 'Onaylanmış izni iptal et', message: 'İzin iptal edilecek, yıllık izinse günler bakiyeye geri eklenecek. İlgililere bildirim gider.', confirmText: 'İptal et', danger: true, input: { label: 'İptal nedeni', required: true } }
      : { title: 'Başvuruyu iptal et', message: 'Başvurunuz iptal edilecek ve onaylayıcılara bildirilecek.', confirmText: 'İptal et', danger: true })
    if (c) act.mutate({ action: 'cancel', comment: approved ? String(c) : undefined })
  }

  return (
    <div>
      <button onClick={() => (window.history.length > 1 ? nav(-1) : nav('/requests'))} className="mb-4 inline-flex cursor-pointer items-center gap-1.5 text-xs font-semibold muted hover:text-primary"><ArrowLeft className="h-3.5 w-3.5" /> Geri</button>
      <div className="mb-6 flex flex-col gap-4 lg:flex-row lg:items-center lg:justify-between">
        <div className="flex min-w-0 items-center gap-4">
          <span className="grid h-16 w-16 shrink-0 place-items-center rounded-[22px_22px_22px_6px]" style={{ background: tint(s.form.color, 0.16), color: s.form.color }}><DynamicIcon name={s.form.icon} className="h-7 w-7" /></span>
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2"><span className="font-display text-sm font-bold text-primary">{s.number}</span><Badge tone={submissionMeta[s.status].tone} dot>{submissionMeta[s.status].label}</Badge></div>
            <h1 className="text-[28px] leading-tight font-bold">{s.form.name}</h1>
            <p className="text-sm muted">{s.summary}</p>
          </div>
        </div>
        <div className="flex flex-wrap gap-2">
          {s.canApprove && <><button className="btn-success" disabled={act.isPending} onClick={approve}><Check className="h-4 w-4" /> Onayla</button><button className="btn-danger" disabled={act.isPending} onClick={reject}><X className="h-4 w-4" /> Reddet</button></>}
          {s.canComplete && <button className="btn-primary" disabled={act.isPending} onClick={async () => { const c = await confirm({ title: 'Başvuruyu tamamla', message: 'İşlemin yapıldığını onaylıyor musunuz? Başvuru sahibine bildirim gönderilir.', confirmText: 'Tamamlandı', input: { label: 'Açıklama (isteğe bağlı)' } }); if (c) act.mutate({ action: 'complete', comment: c === 'ok' ? undefined : c }) }}><CheckCheck className="h-4 w-4" /> Tamamlandı olarak işaretle</button>}
          {s.canCancel && <button className="btn-secondary" disabled={act.isPending} onClick={cancel}><Ban className="h-4 w-4" /> İptal et</button>}
        </div>
      </div>

      {/* Onay adımları */}
      <div className="card mb-6 p-5">
        <ol className="stagger flex flex-col gap-0 md:flex-row md:overflow-x-auto">
          <FlowStep done state="bg-teal text-[#0d1320]" icon={<Check className="h-4 w-4" />} title="Başvuru" sub={fmt.smart(s.createdAt)} />
          {s.steps.map((st) => (
            <FlowStep key={st.index} done={st.state === 'approved' || st.state === 'skipped'} current={st.state === 'current'}
              state={cn(st.state === 'approved' && 'bg-teal text-[#0d1320]', st.state === 'rejected' && 'bg-danger text-white', st.state === 'skipped' && 'bg-muted text-surface',
                st.state === 'current' && 'bg-amber text-[#17243b] ring-4 ring-amber/25', (st.state === 'waiting' || st.state === 'cancelled') && 'bg-canvas-2 text-muted')}
              icon={st.state === 'approved' ? <Check className="h-4 w-4" /> : st.state === 'rejected' ? <X className="h-4 w-4" /> : st.state === 'skipped' ? <SkipForward className="h-4 w-4" /> : st.state === 'current' ? <Clock className="h-4 w-4" /> : <Circle className="h-3 w-3" />}
              title={st.name} sub={st.approvers.map((a) => a.fullName).join(', ') || (st.state === 'skipped' ? 'Otomatik geçildi' : '—')} />
          ))}
          {(s.status === 'Approved' || s.status === 'Completed') && (
            <FlowStep done={s.status === 'Completed'} state={s.status === 'Completed' ? 'bg-teal text-[#0d1320]' : 'bg-primary text-on-primary'} icon={<CheckCheck className="h-4 w-4" />}
              title={s.status === 'Completed' ? 'Tamamlandı' : 'Uygulamada'} sub={s.assignee?.fullName ?? ''} />
          )}
        </ol>
      </div>

      <div className="grid gap-6 lg:grid-cols-[1fr_360px]">
        <div className="space-y-6">
          <Card title="Başvuru bilgileri">
            <dl className="grid gap-x-6 gap-y-4 sm:grid-cols-2">
              {s.fields.map((f) => (
                <div key={f.key} className={cn('border-l-2 border-line pl-3', f.type === 'textarea' && 'sm:col-span-2')}>
                  <dt className="text-xs muted">{f.label}</dt>
                  <dd className="mt-0.5 text-[15px] font-semibold break-words whitespace-pre-wrap">{f.display}</dd>
                </div>
              ))}
            </dl>
            {s.files.length > 0 && <div className="mt-5 border-t border-line pt-4"><div className="mb-2 text-xs font-semibold muted">Ekler</div><FileList files={s.files} /></div>}
          </Card>
          <Card title="İşlem geçmişi">
            <ol className="space-y-4">
              {s.actions.map((a) => (
                <li key={a.id} className="flex gap-3">
                  {a.actor ? <Avatar name={a.actor.fullName} size={30} /> : <span className="grid h-[30px] w-[30px] place-items-center rounded-full bg-canvas-2"><SkipForward className="h-3.5 w-3.5 text-muted" /></span>}
                  <div className="min-w-0 flex-1">
                    <div className="text-sm"><b className="text-fg">{a.actor?.fullName ?? 'Sistem'}</b> <span className="muted">{actionText[a.action]}</span>{a.stepName && <span className="muted"> · {a.stepName}</span>}</div>
                    {a.comment && <p className="mt-1.5 rounded-[4px_16px_16px_16px] bg-canvas-2 px-3.5 py-2.5 text-sm">{a.comment}</p>}
                    <div className="mt-0.5 text-[11px] muted">{fmt.dateTime(a.createdAt)}</div>
                  </div>
                </li>
              ))}
            </ol>
            {s.status !== 'Cancelled' && (
              <div className="mt-5 flex gap-2 border-t border-line pt-4">
                <input className="input" value={comment} onChange={(e) => setComment(e.target.value)} placeholder="Açıklama ekleyin…" aria-label="Açıklama" />
                <button className="btn-secondary" disabled={!comment.trim() || act.isPending} onClick={() => act.mutate({ action: 'comments', comment })}>{act.isPending ? <Spinner /> : <MessageSquare className="h-4 w-4" />} Ekle</button>
              </div>
            )}
          </Card>
        </div>
        <aside className="space-y-6">
          <Card title="Başvuran">
            <div className="flex items-center gap-3"><Avatar name={s.submitter.fullName} size={40} /><div><div className="font-semibold text-fg">{s.submitter.fullName}</div><div className="text-xs muted">{s.submitterTitle}</div></div></div>
            <div className="mt-4"><DefinitionList items={[
              { label: 'Departman', value: s.department?.name }, { label: 'Modül', value: s.form.module }, { label: 'Sorumlu birim', value: s.form.ownerDepartment?.name },
              { label: 'Oluşturma', value: fmt.dateTime(s.createdAt) }, { label: 'Son güncelleme', value: fmt.relative(s.updatedAt) },
              ...(s.amount != null ? [{ label: 'Tutar', value: fmt.money(s.amount) }] : []), ...(s.completedAt ? [{ label: 'Tamamlanma', value: fmt.dateTime(s.completedAt) }] : []),
            ]} /></div>
          </Card>
        </aside>
      </div>
    </div>
  )
}
