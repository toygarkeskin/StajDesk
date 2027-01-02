import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Fingerprint, KeyRound, Trash2 } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { toast } from 'sonner'
import { Card, Field, Spinner } from '@/components/ui'
import { useConfirm } from '@/components/confirm'
import { api, ApiError, errorMessage } from '@/lib/api'
import { fmt } from '@/lib/format'
import { passkeyErrorMessage, passkeySupported, registerPasskey } from '@/lib/passkey'
import { cn } from '@/lib/utils'

interface Passkey { id: string; name: string; createdAt: string; lastUsedAt?: string | null }

const passwordError = (e: unknown) => (e instanceof ApiError ? e.errors?.currentPassword?.[0] : undefined)

/** Passkey yönetimi. Parola ve e-posta kodu girişi her zaman alternatif olarak kalır; passkey eklemek onları kapatmaz. */
export function PasskeyCard() {
  const qc = useQueryClient()
  const confirm = useConfirm()
  const [name, setName] = useState('')
  const [password, setPassword] = useState('')
  const list = useQuery({ queryKey: ['passkeys'], queryFn: () => api.get<Passkey[]>('/passkeys') })
  const add = useMutation({
    mutationFn: () => registerPasskey(name.trim() || 'Passkey', password),
    onSuccess: () => { setName(''); setPassword(''); qc.invalidateQueries({ queryKey: ['passkeys'] }); toast.success('Passkey eklendi.') },
    onError: (e) => { if (!passwordError(e)) toast.error(e instanceof ApiError ? errorMessage(e) : passkeyErrorMessage(e)) },
  })
  const wrongPassword = passwordError(add.error)
  const submit = (e: FormEvent) => { e.preventDefault(); add.mutate() }
  const remove = useMutation({
    mutationFn: (id: string) => api.del(`/passkeys/${id}`),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ['passkeys'] }); toast.success('Passkey silindi.') },
    onError: (e) => toast.error(errorMessage(e)),
  })

  return (
    <Card title="Passkey" className="max-w-lg">
      <p className="text-sm muted">Parola yazmadan, cihazınızın parmak izi, yüz tanıma ya da PIN doğrulamasıyla giriş yapın. Biyometrik veriniz cihazınızdan çıkmaz; sunucuya yalnızca açık anahtar kaydedilir.</p>
      {list.data && list.data.length > 0 && (
        <ul className="mt-4 space-y-2" aria-label="Kayıtlı passkey'ler">
          {list.data.map((p) => (
            <li key={p.id} className="flex items-center justify-between gap-3 rounded-2xl bg-canvas-2 px-3 py-2.5 text-sm">
              <span className="flex min-w-0 items-center gap-2"><Fingerprint className="h-5 w-5 shrink-0 text-teal" /><span className="min-w-0"><span className="block truncate font-medium">{p.name}</span>
                <span className="block text-xs muted">Eklenme {fmt.date(p.createdAt)} · {p.lastUsedAt ? `son kullanım ${fmt.date(p.lastUsedAt)}` : 'henüz kullanılmadı'}</span></span></span>
              <button type="button" className="p-1 text-muted hover:text-danger-fg" aria-label={`${p.name} passkey'ini sil`} disabled={remove.isPending}
                onClick={async () => { if (await confirm({ title: 'Passkey silinsin mi?', message: `"${p.name}" ile artık giriş yapılamaz. Parola ve doğrulama koduyla girişiniz etkilenmez.`, confirmText: 'Sil', danger: true })) remove.mutate(p.id) }}>
                <Trash2 className="h-4 w-4" />
              </button>
            </li>
          ))}
        </ul>
      )}
      {passkeySupported() ? (
        <form className="mt-4 space-y-4" noValidate onSubmit={submit}>
          <Field label="Passkey adı" htmlFor="passkey-name"><input id="passkey-name" className="input" value={name} maxLength={80} placeholder="Ör. İş telefonum" onChange={(e) => setName(e.target.value)} /></Field>
          <Field label="Passkey eklemek için mevcut parolanız" htmlFor="passkey-password" error={wrongPassword}>
            <input id="passkey-password" type="password" autoComplete="current-password" className={cn('input', wrongPassword && 'input-error')} value={password} onChange={(e) => { setPassword(e.target.value); add.reset() }} />
          </Field>
          <button className="btn-primary" disabled={!password || add.isPending}>{add.isPending ? <Spinner /> : <KeyRound className="h-4 w-4" />} Passkey ekle</button>
        </form>
      ) : <p className="mt-4 text-xs muted">Bu tarayıcı passkey desteklemiyor ya da güvenli olmayan bir adrestesiniz (HTTPS ya da localhost gerekir).</p>}
    </Card>
  )
}
