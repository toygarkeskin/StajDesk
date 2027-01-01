import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, Lock, MessagesSquare, Send, ShieldCheck, Trash2 } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { toast } from 'sonner'
import { useConfirm } from '@/components/confirm'
import { Avatar, Drawer, EmptyState, Spinner, UserPicker } from '@/components/ui'
import { api, errorMessage } from '@/lib/api'
import { E2eeEngine } from '@/lib/e2ee/engine'
import { e2eeSupported, useE2ee } from '@/lib/e2ee/useE2ee'
import { fmt } from '@/lib/format'
import { usePollInterval } from '@/lib/realtime'
import type { Conversation, DirectoryEntry, Message } from '@/lib/types'
import { cn } from '@/lib/utils'
import { useUnsavedChanges } from '@/lib/unsaved'
import { useAuth } from '@/store/auth'

interface E2eeConversation { user: Conversation['user']; jobTitle?: string | null; lastAt: string; unread: number; lastFromMe: boolean; lastMessageId: number }
interface ViewMessage { key: string; id: number; senderId: string; body: string; createdAt: string; readAt?: string | null; legacy?: boolean; failed?: boolean }

export default function Messages() {
  const me = useAuth((s) => s.user)!
  const qc = useQueryClient()
  const confirm = useConfirm()
  const [sp, setSp] = useSearchParams()
  const other = sp.get('u')
  const poll = usePollInterval(10000)
  const e2ee = useE2ee()
  const client = e2ee.data ?? null
  const [security, setSecurity] = useState(false)

  // Sohbet listesi: eski düz metin sohbetler + şifreli sohbetler. Şifreli mesajın önizlemesi yalnızca bu cihazda çözülmüş metindir.
  const convs = useQuery({
    queryKey: ['conversations', !!client],
    refetchInterval: poll,
    queryFn: async (): Promise<Conversation[]> => {
      const [legacy, enc] = await Promise.all([api.get<Conversation[]>('/messages/conversations'), api.get<E2eeConversation[]>('/e2ee/conversations')])
      const byUser = new Map<string, Conversation>(legacy.map((c) => [c.user.id, c]))
      for (const c of enc) {
        const preview = (client && (await client.preview(c.user.id))) || '🔒 Şifreli mesaj'
        const old = byUser.get(c.user.id)
        const merged: Conversation = { user: c.user, jobTitle: c.jobTitle ?? old?.jobTitle, lastMessage: preview, lastAt: c.lastAt, unread: c.unread + (old?.unread ?? 0), lastFromMe: c.lastFromMe }
        byUser.set(c.user.id, old && new Date(old.lastAt) > new Date(c.lastAt) ? { ...old, unread: merged.unread } : merged)
      }
      return [...byUser.values()].sort((a, b) => +new Date(b.lastAt) - +new Date(a.lastAt))
    },
  })

  // Sohbet: eski düz metin mesajlar (salt okunur) + bu cihazda çözülen şifreli mesajlar
  const thread = useQuery({
    queryKey: ['thread', other, !!client],
    enabled: !!other,
    refetchInterval: poll,
    queryFn: async (): Promise<ViewMessage[]> => {
      const legacy = await api.get<Message[]>(`/messages/${other}`)
      const out: ViewMessage[] = legacy.map((m) => ({ key: `l${m.id}`, id: m.id, senderId: m.senderId, body: m.body, createdAt: m.createdAt, readAt: m.readAt, legacy: true }))
      if (client) {
        const t = await client.sync(other!)
        const receipt = await client.receipt(other!)
        out.push(...t.messages.map((m) => ({ key: `e${m.id}`, id: m.id, senderId: m.senderId, body: m.body, createdAt: m.createdAt, readAt: m.senderId === me.id && m.id <= receipt ? 'x' : null, failed: m.failed })))
      }
      return out.sort((a, b) => +new Date(a.createdAt) - +new Date(b.createdAt))
    },
  })

  const otherInfo = useQuery({
    queryKey: ['msg-user', other], enabled: !!other && !convs.data?.some((c) => c.user.id === other),
    queryFn: () => api.get<DirectoryEntry>(`/directory/${other}`),
  })
  const current = convs.data?.find((c) => c.user.id === other)
  const name = current?.user.fullName ?? otherInfo.data?.fullName ?? ''
  // Taslak kişiye bağlıdır: başka sohbete geçince yazılan metin orada görünmez (yanlış kişiye gitmesin), geri dönünce durur
  const [drafts, setDrafts] = useState<Record<string, string>>({})
  const body = (other && drafts[other]) || ''
  const setDraft = (to: string, text: string) => setDrafts((d) => ({ ...d, [to]: text }))
  useUnsavedChanges(Object.values(drafts).some((t) => t.trim() !== ''))
  // Yalnızca mesaj listesi kaydırılır (scrollIntoView tüm sayfayı da kaydırıyordu). Sohbet değişince anında, yeni mesajda yumuşak.
  const list = useRef<HTMLDivElement>(null)
  const lastOther = useRef<string | null>(null)
  useEffect(() => {
    const el = list.current
    if (!el || !thread.data) return
    const switched = lastOther.current !== other
    lastOther.current = other
    el.scrollTo({ top: el.scrollHeight, behavior: switched ? 'instant' : 'smooth' })
  }, [thread.data, other])
  useEffect(() => { if (thread.data) { qc.invalidateQueries({ queryKey: ['msg-count'] }); qc.invalidateQueries({ queryKey: ['conversations'] }) } }, [thread.data?.length]) // eslint-disable-line react-hooks/exhaustive-deps
  const send = useMutation({
    mutationFn: ({ to, text }: { to: string; text: string }) => client!.send(to, text),
    onSuccess: (_, { to }) => { setDraft(to, ''); qc.invalidateQueries({ queryKey: ['thread', to] }); qc.invalidateQueries({ queryKey: ['conversations'] }) },
    onError: (e) => toast.error(errorMessage(e)),
  })

  const unsupported = !e2eeSupported()
  const composerOff = !client || send.isPending
  const notice = me.isDemo ? 'Demo hesabında mesaj gönderilemez; örnek sohbetleri okuyabilirsiniz.' : unsupported
    ? 'Şifreli mesajlaşma için güvenli bağlantı (HTTPS) ve güncel bir tarayıcı gerekir. Mesaj gönderemezsiniz; eski mesajlarınızı okuyabilirsiniz.'
    : e2ee.isError ? `Şifreleme başlatılamadı: ${errorMessage(e2ee.error)}` : null

  return (
    <div className="card grid h-[calc(100dvh-11rem)] min-h-[520px] !rounded-[28px] overflow-hidden md:h-[calc(100dvh-9.5rem)] md:grid-cols-[320px_minmax(0,1fr)]">
      <aside className={cn('flex min-h-0 flex-col bg-canvas-2', other && 'hidden md:flex')}>
        <div className="border-b border-line p-4">
          <div className="mb-3 flex items-center justify-between"><h1 className="text-lg font-bold">Mesajlar</h1>
            <span className="inline-flex items-center gap-1 text-[11px] muted"><Lock className="h-3 w-3" />Uçtan uca şifreli</span></div>
          <UserPicker value={null} onChange={(u) => u && setSp({ u: u.id })} placeholder="Yeni sohbet: çalışan ara…" />
        </div>
        <ul className="min-h-0 flex-1 space-y-1 overflow-y-auto px-2 pb-2 scroll-thin">
          {convs.data?.length === 0 && <EmptyState icon={<MessagesSquare className="h-5 w-5" />} title="Henüz sohbetiniz yok" />}
          {convs.data?.map((c) => (
            <li key={c.user.id}>
              <button onClick={() => setSp({ u: c.user.id })} className={cn('flex w-full cursor-pointer items-center gap-3 rounded-2xl px-3 py-3 text-left transition-colors hover:bg-surface', other === c.user.id && 'bg-surface shadow-soft')}>
                <Avatar name={c.user.fullName} size={38} userId={c.user.id} />
                <span className="min-w-0 flex-1">
                  <span className="flex items-center justify-between gap-2"><span className="truncate text-sm font-semibold text-fg">{c.user.fullName}</span><span className="shrink-0 text-[11px] muted">{fmt.smart(c.lastAt)}</span></span>
                  <span className="flex items-center gap-2"><span className={cn('truncate text-xs', c.unread ? 'font-semibold text-fg' : 'muted')}>{c.lastFromMe && 'Siz: '}{c.lastMessage}</span>{c.unread > 0 && <span className="ml-auto rounded-full bg-primary px-1.5 text-[10px] font-bold leading-[18px] text-on-primary">{c.unread}</span>}</span>
                </span>
              </button>
            </li>
          ))}
        </ul>
      </aside>
      <section className={cn('flex min-w-0 flex-col', !other && 'hidden md:flex')}>
        {!other ? <div className="grid flex-1 place-items-center"><EmptyState icon={<MessagesSquare className="h-5 w-5" />} title="Bir sohbet seçin" description="Soldan bir sohbet seçin veya yeni bir çalışan arayın." /></div> : (
          <>
            <header className="flex items-center gap-3 border-b border-line px-4 py-3">
              <button className="btn-ghost btn-icon md:hidden" onClick={() => setSp({})} aria-label="Geri"><ArrowLeft className="h-4 w-4" /></button>
              {name && <Avatar name={name} size={34} userId={other} />}<div className="min-w-0 flex-1"><div className="truncate font-semibold text-fg">{name}</div><div className="truncate text-xs muted">{current?.jobTitle ?? otherInfo.data?.jobTitle}</div></div>
              <button className="btn-ghost text-xs" onClick={() => setSecurity(true)} disabled={!client}><ShieldCheck className="h-4 w-4" /> Güvenlik</button>
            </header>
            {notice && <div role="status" className="border-b border-amber/30 bg-amber/15 px-4 py-2 text-xs text-amber-fg">{notice}</div>}
            <div ref={list} className="min-h-0 flex-1 space-y-2 overflow-y-auto p-4 scroll-thin">
              {(thread.isLoading || e2ee.isLoading) && <div className="grid place-items-center p-6"><Spinner /></div>}
              {thread.data?.map((m) => {
                const mine = m.senderId === me.id
                return (
                  <div key={m.key} className={cn('flex animate-in', mine ? 'justify-end' : 'justify-start')}>
                    <div className={cn('max-w-[78%] rounded-[20px] px-4 py-2.5 text-sm break-words', mine ? 'rounded-br-[4px] bg-primary text-on-primary' : 'rounded-bl-[4px] bg-canvas-2 text-fg', m.failed && 'italic opacity-80')}>
                      <p className="whitespace-pre-wrap">{m.body}</p>
                      <div className={cn('mt-0.5 flex items-center justify-end gap-1 text-right text-[10px]', mine ? 'text-on-primary/70' : 'muted')}>
                        {m.legacy ? <span title="Bu mesaj uçtan uca şifrelemeden önce gönderildi ve sunucuda düz metin olarak durur">şifresiz (eski)</span> : <Lock className="h-2.5 w-2.5" aria-label="Uçtan uca şifreli" />}
                        {fmt.time(m.createdAt)}{mine && m.readAt && ' · okundu'}
                      </div>
                    </div>
                  </div>
                )
              })}
            </div>
            <form className="flex gap-2 border-t border-line p-3" onSubmit={(e) => { e.preventDefault(); if (body.trim() && !composerOff) send.mutate({ to: other, text: body.trim() }) }}>
              <input className="input !rounded-full" value={body} onChange={(e) => setDraft(other, e.target.value)} placeholder={client ? 'Şifreli mesaj yazın…' : me.isDemo ? 'Demoda mesaj gönderme kapalı' : 'Şifreleme hazırlanıyor…'} aria-label="Mesaj" maxLength={4000} disabled={!client} />
              <button className="btn-primary btn-icon shrink-0 !rounded-full" disabled={!body.trim() || composerOff} aria-label="Gönder">{send.isPending ? <Spinner /> : <Send className="h-4 w-4" />}</button>
            </form>
          </>
        )}
      </section>
      {client && other && (
        <Drawer open={security} onClose={() => setSecurity(false)} title="Güvenlik" subtitle="Uçtan uca şifreleme" width="max-w-md">
          <SecurityPanel otherId={other} otherName={name} confirm={confirm} onWiped={() => { setSecurity(false); qc.removeQueries({ queryKey: ['e2ee-client'] }); qc.invalidateQueries() }} />
        </Drawer>
      )}
    </div>
  )
}

function SecurityPanel({ otherId, otherName, confirm, onWiped }: { otherId: string; otherName: string; confirm: ReturnType<typeof useConfirm>; onWiped: () => void }) {
  const { data: client } = useE2ee()
  const qc = useQueryClient()
  const theirs = useQuery({ queryKey: ['e2ee-devices', otherId], queryFn: () => client!.devicesOf(otherId), enabled: !!client })
  const mine = useQuery({ queryKey: ['e2ee-my-devices'], queryFn: () => client!.myDevices(), enabled: !!client })
  const revoke = useMutation({
    mutationFn: async (id: string) => { await client!.revoke(id); return id === client!.deviceId },
    onSuccess: (self) => { toast.success('Cihaz kaldırıldı.'); if (self) onWiped(); else qc.invalidateQueries({ queryKey: ['e2ee-my-devices'] }) },
    onError: (e) => toast.error(errorMessage(e)),
  })
  if (!client) return null
  return (
    <div className="space-y-6 text-sm">
      <p className="muted">Bu sohbetteki mesajlar yalnızca sizin ve {otherName}'in cihazlarında okunabilir; sunucu içeriği göremez. Karşınızdaki kişinin gerçekten o olduğundan emin olmak için aşağıdaki güvenlik kodlarını başka bir kanaldan (yüz yüze ya da telefonla) karşılaştırın.</p>
      <section>
        <h3 className="mb-2 font-semibold">{otherName} — cihaz güvenlik kodları</h3>
        {theirs.isLoading ? <Spinner /> : theirs.data?.length === 0 ? <p className="muted">Henüz şifreli mesaj alabilen bir cihazı yok.</p> : (
          <ul className="space-y-2">{theirs.data?.map((d) => (
            <li key={d.id} className="rounded-lg border border-line p-3"><div className="text-xs font-medium">{d.name}</div><code className="mt-1 block break-words font-mono text-xs">{E2eeEngine.fingerprint(d.identityKey)}</code></li>
          ))}</ul>
        )}
      </section>
      <section>
        <h3 className="mb-2 font-semibold">Cihazlarınız</h3>
        <ul className="space-y-2">{mine.data?.map((d) => (
          <li key={d.id} className="flex items-start justify-between gap-2 rounded-lg border border-line p-3">
            <div className="min-w-0"><div className="text-xs font-medium">{d.name}{d.id === client.deviceId && <span className="ml-1.5 rounded-md bg-primary/12 px-1 text-[10px] text-primary">bu cihaz</span>}</div>
              <code className="mt-1 block break-words font-mono text-xs">{E2eeEngine.fingerprint(d.identityKey)}</code></div>
            <button className="p-1 text-muted hover:text-danger-fg" aria-label={`${d.name} cihazını kaldır`} disabled={revoke.isPending}
              onClick={async () => { if (await confirm({ title: 'Cihaz kaldırılsın mı?', message: d.id === client.deviceId ? 'Bu cihazdaki şifreleme anahtarları ve çözülmüş mesajlar silinir; eski şifreli mesajları bir daha okuyamazsınız.' : 'Bu cihaz yeni şifreli mesajları artık alamaz.', confirmText: 'Kaldır', danger: true })) revoke.mutate(d.id) }}>
              <Trash2 className="h-4 w-4" /></button>
          </li>
        ))}</ul>
        <p className="mt-2 text-xs muted">Ortak bir bilgisayar kullandıysanız çıkmadan önce bu cihazı kaldırın. Yeni bir cihaz eski şifreli mesajları göremez; yalnızca eklendikten sonraki mesajları alır.</p>
      </section>
    </div>
  )
}
