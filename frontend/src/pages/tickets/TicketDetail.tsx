import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AlarmClock, ArrowLeft, CheckCircle2, Cpu, History, Lock, Paperclip, Pencil, Send, Sparkles, Trash2, Wand2 } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { Avatar, Badge, Card, ColorDot, DefinitionList, ErrorState, FileList, FileUploader, Skeleton, Spinner, Toggle } from '@/components/ui'
import { useConfirm } from '@/components/confirm'
import { api, errorMessage } from '@/lib/api'
import { fmt, historyFieldLabel, priorityMeta, statusMeta } from '@/lib/format'
import { useCategories, useGroups } from '@/lib/queries'
import type { FileDto, TicketDetail as T, TicketPriority, TicketStatus } from '@/lib/types'
import { cn } from '@/lib/utils'
import { useUnsavedChanges } from '@/lib/unsaved'
import { useCan } from '@/store/auth'

export default function TicketDetail() {
  const { id } = useParams()
  const nav = useNavigate()
  const qc = useQueryClient()
  const confirm = useConfirm()
  const { can, user } = useCan()
  const q = useQuery({ queryKey: ['ticket', id], queryFn: () => api.get<T>(`/tickets/${id}`) })
  const groups = useGroups()
  const categories = useCategories()
  const [reply, setReply] = useState('')
  useUnsavedChanges(reply.trim() !== '')
  const [internal, setInternal] = useState(false)
  const [files, setFiles] = useState<FileDto[]>([])
  const [editing, setEditing] = useState(false)

  const refresh = (t?: T) => {
    if (t) qc.setQueryData(['ticket', id], t)
    else qc.invalidateQueries({ queryKey: ['ticket', id] })
    qc.invalidateQueries({ queryKey: ['tickets'] })
    qc.invalidateQueries({ queryKey: ['dashboard'] })
  }
  const status = useMutation({
    mutationFn: (v: { status: TicketStatus; note?: string }) => api.patch<T>(`/tickets/${id}/status`, v),
    onSuccess: (t) => { refresh(t); toast.success('Talep durumu güncellendi.') },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const assign = useMutation({
    mutationFn: (v: { groupId?: number | null; assigneeId?: string | null }) => api.patch<T>(`/tickets/${id}/assign`, v),
    onSuccess: (t) => { refresh(t); toast.success('Atama güncellendi.') },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const comment = useMutation({
    mutationFn: async () => {
      if (files.length) await api.post(`/tickets/${id}/attachments${internal ? '?isInternal=true' : ''}`, files.map((f) => f.id))
      if (reply.trim()) await api.post(`/tickets/${id}/comments`, { body: reply, isInternal: internal })
    },
    onSuccess: () => { setReply(''); setFiles([]); setInternal(false); refresh(); toast.success('Yanıtınız eklendi.') },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const update = useMutation({
    mutationFn: (v: { title: string; description: string; categoryId: number; priority: TicketPriority; type: string; assetId?: number | null }) => api.put<T>(`/tickets/${id}`, v),
    onSuccess: (t) => { refresh(t); setEditing(false); toast.success('Talep güncellendi.') },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const del = useMutation({
    mutationFn: () => api.del(`/tickets/${id}`),
    onSuccess: () => { toast.success('Talep silindi.'); qc.invalidateQueries({ queryKey: ['tickets'] }); nav('/tickets') },
  })

  const timeline = useMemo(() => {
    if (!q.data) return []
    return [
      ...q.data.comments.map((c) => ({ kind: 'comment' as const, at: c.createdAt, c })),
      ...q.data.history.filter((h) => h.field !== 'created').map((h) => ({ kind: 'history' as const, at: h.createdAt, h })),
    ].sort((a, b) => a.at.localeCompare(b.at))
  }, [q.data])

  if (q.isLoading) return <div className="grid gap-6 lg:grid-cols-3"><Skeleton className="h-96 lg:col-span-2" /><Skeleton className="h-96" /></div>
  if (q.error || !q.data) return <ErrorState error={q.error} onRetry={q.refetch} />
  const t = q.data
  const isRequester = t.requester.id === user?.id
  const changeStatus = async (s: TicketStatus) => {
    if (s === 'Resolved' && t.canManage) {
      const note = await confirm({ title: 'Talebi çözüldü olarak işaretle', message: 'Kullanıcıya iletilecek çözüm açıklamasını yazınız.', confirmText: 'Çözüldü', input: { label: 'Çözüm açıklaması', required: true } })
      if (note) status.mutate({ status: s, note })
      return
    }
    if (s === 'Closed' && !isRequester) {
      if (!(await confirm({ title: 'Talebi kapat', message: 'Kapatılan talebe yorum eklenemez ve yeniden açılamaz.', confirmText: 'Kapat' }))) return
    }
    status.mutate({ status: s })
  }
  const statusButtonLabel: Record<TicketStatus, string> = { Open: 'Açık yap', InProgress: isRequester && t.status === 'Resolved' ? 'Sorun devam ediyor' : 'İşleme al', Pending: 'Beklemeye al', Resolved: 'Çözüldü', Closed: isRequester ? 'Onayla ve kapat' : 'Kapat' }

  return (
    <div>
      <Link to="/tickets" className="mb-4 inline-flex items-center gap-1.5 text-xs font-semibold muted hover:text-primary"><ArrowLeft className="h-3.5 w-3.5" /> Talepler</Link>
      <div className="mb-6 border-l-4 pl-4" style={{ borderColor: t.categoryColor }}>
        <div className="flex flex-wrap items-center gap-2">
          <span className="font-display text-sm font-bold text-primary">#{t.id}</span>
          <Badge tone={statusMeta[t.status].tone} dot>{statusMeta[t.status].label}</Badge>
          <Badge tone={priorityMeta[t.priority].tone}>{priorityMeta[t.priority].label}</Badge>
          <Badge>{t.type === 'Incident' ? 'Arıza' : 'Hizmet talebi'}</Badge>
          {t.isOverdue && <Badge tone="red">SLA aşıldı</Badge>}
        </div>
        <h1 className="mt-2 text-[28px] leading-tight font-bold break-words">{t.title}</h1>
        <p className="mt-1 text-sm muted">{t.requester.fullName} tarafından {fmt.dateTime(t.createdAt)} tarihinde açıldı</p>
      </div>

      <div className="grid gap-5 xl:grid-cols-[300px_minmax(0,1fr)_320px] xl:items-start">
        {/* Sağ sütun: durum ve atama (dar ekranda en üstte) */}
        <aside className="space-y-5 xl:order-3">
          <div className="card-ink space-y-2 !rounded-[24px] p-4 empty:hidden [&>button]:w-full">
            {t.allowedTransitions.map((s) => (
              <button key={s} disabled={status.isPending} onClick={() => changeStatus(s)}
                className={s === 'Resolved' || (s === 'Closed' && isRequester) ? 'btn-success' : s === 'InProgress' && !isRequester ? 'btn-primary' : 'btn bg-white/10 text-white hover:bg-white/20'}>
                {s === 'Resolved' && <CheckCircle2 className="h-4 w-4" />}{statusButtonLabel[s]}
              </button>
            ))}
            {t.canEdit && <button className="btn bg-white/10 text-white hover:bg-white/20" onClick={() => setEditing((v) => !v)}><Pencil className="h-4 w-4" /> Düzenle</button>}
            {can('tickets.delete') && (
              <button className="btn text-[#ff9aab] hover:bg-white/10" onClick={async () => (await confirm({ title: `#${t.id} talebini sil`, message: 'Talep, yorumları ve geçmişiyle birlikte kalıcı olarak silinecek.', confirmText: 'Kalıcı olarak sil', danger: true })) && del.mutate()} aria-label="Talebi sil"><Trash2 className="h-4 w-4" /></button>
            )}
          </div>
          <Card title="Atama">
            {t.canManage ? (
              <div className="space-y-3">
                <label className="block"><span className="label">Destek grubu</span>
                  <select className="input" value={t.groupId ?? ''} disabled={assign.isPending} onChange={(e) => assign.mutate({ groupId: e.target.value ? Number(e.target.value) : null, assigneeId: t.assignee?.id ?? null })}>
                    <option value="">Grup yok</option>{groups.data?.filter((g) => g.isSupportGroup).map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
                  </select>
                </label>
                <label className="block"><span className="label">Atanan personel</span>
                  <select className="input" value={t.assignee?.id ?? ''} disabled={assign.isPending} onChange={(e) => assign.mutate({ groupId: t.groupId ?? null, assigneeId: e.target.value || null })}>
                    <option value="">Atanmamış</option>
                    {/* Atanan kişi seçili grubun üyesi değilse de (ör. "Üzerime al") listede görünmeli; aksi halde kutu yanlışlıkla "Atanmamış" gösterir */}
                    {[...(t.assignee ? [{ userId: t.assignee.id, fullName: t.assignee.fullName }] : []),
                      ...(groups.data?.find((g) => g.id === t.groupId)?.members ?? groups.data?.filter((g) => g.isSupportGroup).flatMap((g) => g.members) ?? [])]
                      .filter((m, i, a) => a.findIndex((x) => x.userId === m.userId) === i)
                      .map((m) => <option key={m.userId} value={m.userId}>{m.fullName}</option>)}
                  </select>
                </label>
                {t.assignee?.id !== user?.id && <button className="btn-secondary w-full" onClick={() => assign.mutate({ groupId: t.groupId ?? null, assigneeId: user!.id })}>Üzerime al</button>}
              </div>
            ) : (
              <DefinitionList items={[{ label: 'Grup', value: t.groupName ?? '—' }, { label: 'Atanan', value: t.assignee?.fullName ?? 'Henüz atanmadı' }]} />
            )}
          </Card>
        </aside>

        {/* Orta: konuşma ve geçmiş */}
        <div className="min-w-0 space-y-5 xl:order-2">
          {editing ? (
            <EditTicket t={t} categories={categories.data ?? []} saving={update.isPending} onCancel={() => setEditing(false)} onSave={(v) => update.mutate(v)} />
          ) : (
            <Card>
              <div className="flex items-center gap-3"><Avatar name={t.requester.fullName} size={36} /><div><div className="font-semibold text-fg">{t.requester.fullName}</div><div className="text-xs muted">{t.requesterTitle} · {t.department?.name}</div></div></div>
              <p className="mt-4 whitespace-pre-wrap leading-7">{t.description}</p>
              {t.attachments.length > 0 && <div className="mt-4 border-t border-line pt-4"><div className="mb-2 text-xs font-semibold muted">Ekler</div><TicketFiles files={t.attachments} /></div>}
            </Card>
          )}

          <section aria-label="Talep geçmişi">
            <h2 className="mb-3 flex items-center gap-2 text-base font-semibold"><History className="h-4 w-4 text-primary" /> Etkinlik</h2>
            <ol className="relative space-y-4 before:absolute before:top-2 before:bottom-2 before:left-[15px] before:w-0.5 before:bg-line">
              {timeline.map((item) => item.kind === 'comment' ? (
                <li key={`c${item.c.id}`} data-reveal className="relative flex gap-3">
                  <Avatar name={item.c.author.fullName} size={32} />
                  <div className={cn('card min-w-0 flex-1 !rounded-[6px_22px_22px_22px] p-4', item.c.authorIsStaff && '!bg-primary/8', item.c.isInternal && '!border-dashed !border-amber !bg-amber/10')}>
                    <div className="flex flex-wrap items-center gap-2 text-xs">
                      <span className="font-semibold text-fg">{item.c.author.fullName}</span>
                      {item.c.authorIsStaff && <Badge tone="brand">Destek</Badge>}
                      {item.c.isInternal && <Badge tone="amber"><Lock className="h-3 w-3" /> İç not</Badge>}
                      <span className="muted">{fmt.smart(item.c.createdAt)}</span>
                    </div>
                    <p className="mt-2 whitespace-pre-wrap text-sm leading-6">{item.c.body}</p>
                  </div>
                </li>
              ) : (
                <li key={`h${item.h.id}`} className="relative flex items-center gap-3 pl-1 text-xs">
                  <span className="relative z-10 grid h-6 w-6 shrink-0 place-items-center rounded-lg border border-line bg-surface">
                    {item.h.field === 'rule' ? <Wand2 className="h-3 w-3 text-primary" /> : <Sparkles className="h-3 w-3 text-muted" />}
                  </span>
                  <span className="muted">
                    <b className="text-fg">{item.h.actor?.fullName ?? 'Sistem'}</b> · {historyFieldLabel[item.h.field] ?? item.h.field}
                    {item.h.oldValue && <> <s>{item.h.oldValue}</s> →</>} {item.h.newValue && <b className="text-fg">{item.h.newValue}</b>} · {fmt.smart(item.h.createdAt)}
                  </span>
                </li>
              ))}
              {timeline.length === 0 && <li className="pl-10 text-sm muted">Henüz yanıt yok.</li>}
            </ol>
          </section>

          {t.status !== 'Closed' ? (
            <Card title="Yanıt yaz">
              <textarea className="input" rows={4} value={reply} onChange={(e) => setReply(e.target.value)} placeholder={internal ? 'Yalnızca destek ekibinin göreceği iç not…' : 'Mesajınızı yazınız…'} aria-label="Yanıt" />
              <div className="mt-3"><FileUploader value={files} onChange={setFiles} multiple /></div>
              <div className="mt-3 flex flex-wrap items-center justify-between gap-3">
                {can('tickets.manage') ? <Toggle checked={internal} onChange={setInternal} label={<span className="inline-flex items-center gap-1.5"><Lock className="h-3.5 w-3.5" /> İç not (metni ve dosyaları kullanıcı görmez)</span>} /> : <span />}
                <button className="btn-primary" disabled={(!reply.trim() && files.length === 0) || comment.isPending} onClick={() => comment.mutate()}>{comment.isPending ? <Spinner /> : <Send className="h-4 w-4" />} Gönder</button>
              </div>
            </Card>
          ) : (
            <div className="card-flat p-4 text-center text-sm muted">Bu talep kapatılmıştır. Yeni bir sorun için lütfen yeni talep açınız.</div>
          )}
        </div>

        {/* Sol: talep bilgisi */}
        <aside className="space-y-5 xl:order-1">
          <Card title="Detaylar">
            <DefinitionList items={[
              { label: 'Kategori', value: <ColorDot color={t.categoryColor} label={t.categoryName} /> },
              { label: 'Departman', value: t.department?.name },
              { label: 'SLA hedefi', value: <span className={cn('inline-flex items-center gap-1', t.isOverdue && 'text-danger-fg')}><AlarmClock className="h-3.5 w-3.5" /> {fmt.dateTime(t.dueAt)}</span> },
              { label: 'Çözüm', value: t.resolvedAt ? fmt.dateTime(t.resolvedAt) : '—' },
              { label: 'Son güncelleme', value: fmt.relative(t.updatedAt) },
              ...(t.appliedRule ? [{ label: 'Yönlendirme', value: <span className="inline-flex items-center gap-1 text-primary"><Wand2 className="h-3.5 w-3.5" /> {t.appliedRule}</span> }] : []),
              ...(t.requesterPhone ? [{ label: 'Telefon', value: <a href={`tel:${t.requesterPhone.replace(/\s/g, '')}`}>{t.requesterPhone}</a> }] : []),
            ]} />
          </Card>
          {t.asset && (
            <Card title="İlgili cihaz">
              <Link to={`/inventory/${t.asset.id}`} className="flex items-center gap-3 rounded-xl hover:text-primary">
                <span className="grid h-10 w-10 place-items-center rounded-xl bg-primary/12 text-primary"><Cpu className="h-4 w-4" /></span>
                <span><span className="block font-medium">{t.asset.name}</span><span className="block text-xs muted">{t.asset.assetTag}</span></span>
              </Link>
            </Card>
          )}
          {t.attachments.length > 0 && <Card title={<span className="inline-flex items-center gap-2"><Paperclip className="h-4 w-4" /> Ekler ({t.attachments.length})</span>}><TicketFiles files={t.attachments} /></Card>}
        </aside>
      </div>
    </div>
  )
}

/** İç dosyalar yalnızca destek personeline gelir; talep sahibinin görmediği belli olsun diye ayrı listelenir. */
function TicketFiles({ files }: { files: T['attachments'] }) {
  const hidden = files.filter((f) => f.isInternal)
  return (
    <div className="space-y-3">
      <FileList files={files.filter((f) => !f.isInternal)} />
      {hidden.length > 0 && <div><div className="mb-1.5 inline-flex items-center gap-1.5 text-xs font-semibold muted"><Lock className="h-3 w-3" /> İç dosyalar (kullanıcı görmez)</div><FileList files={hidden} /></div>}
    </div>
  )
}

function EditTicket({ t, categories, saving, onCancel, onSave }: { t: T; categories: { id: number; name: string }[]; saving: boolean; onCancel: () => void; onSave: (v: { title: string; description: string; categoryId: number; priority: TicketPriority; type: string; assetId?: number | null }) => void }) {
  const [v, setV] = useState({ title: t.title, description: t.description, categoryId: t.categoryId, priority: t.priority, type: t.type })
  return (
    <Card title="Talebi düzenle" footer={<div className="flex justify-end gap-2"><button className="btn-secondary" onClick={onCancel}>Vazgeç</button><button className="btn-primary" disabled={saving} onClick={() => onSave({ ...v, assetId: t.asset?.id ?? null })}>{saving && <Spinner />} Kaydet</button></div>}>
      <div className="space-y-3">
        <label className="block"><span className="label">Başlık</span><input className="input" value={v.title} onChange={(e) => setV({ ...v, title: e.target.value })} /></label>
        <div className="grid gap-3 sm:grid-cols-3">
          <label className="block"><span className="label">Kategori</span><select className="input" value={v.categoryId} onChange={(e) => setV({ ...v, categoryId: Number(e.target.value) })}>{categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>
          <label className="block"><span className="label">Öncelik</span><select className="input" value={v.priority} onChange={(e) => setV({ ...v, priority: e.target.value as TicketPriority })}>{(['Low', 'Medium', 'High', 'Critical'] as const).map((p) => <option key={p} value={p}>{priorityMeta[p].label}</option>)}</select></label>
          <label className="block"><span className="label">Tür</span><select className="input" value={v.type} onChange={(e) => setV({ ...v, type: e.target.value as T['type'] })}><option value="Incident">Arıza</option><option value="Request">Hizmet talebi</option></select></label>
        </div>
        <label className="block"><span className="label">Açıklama</span><textarea className="input" rows={6} value={v.description} onChange={(e) => setV({ ...v, description: e.target.value })} /></label>
      </div>
    </Card>
  )
}
