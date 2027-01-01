import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Copy, Download, ShieldCheck, ShieldOff, Smartphone } from 'lucide-react'
import { QRCodeSVG } from 'qrcode.react'
import { useState, type FormEvent } from 'react'
import { toast } from 'sonner'
import { Alert, Card, Field, QueryState, Spinner } from '@/components/ui'
import { api, ApiError, errorMessage } from '@/lib/api'
import { fmt } from '@/lib/format'
import { cn } from '@/lib/utils'

interface TotpStatus { enabled: boolean; confirmedAt?: string | null; recoveryCodesLeft: number }
interface TotpSetup { secret: string; uri: string }
type Action = 'setup' | 'renew' | 'disable'

const actionText: Record<Action, { note: string; button: string }> = {
  setup: { note: 'Devam etmek için mevcut parolanızı giriniz.', button: 'Devam et' },
  renew: { note: 'Eski yedek kodların hepsi geçersiz olur. Onaylamak için mevcut parolanızı giriniz.', button: 'Yeni kod üret' },
  disable: { note: 'Kapatırsanız girişte yeniden e-posta kodu istenir. Onaylamak için mevcut parolanızı giriniz.', button: 'Kapat' },
}
const fieldError = (e: unknown, field: string) => (e instanceof ApiError && e.errors?.[field]?.[0]) || errorMessage(e)

/** Doğrulama uygulaması (TOTP) yönetimi. Anahtar ve yedek kodlar yalnızca sayfanın belleğinde durur; tarayıcı deposuna yazılmaz. */
export function TotpCard() {
  const qc = useQueryClient()
  const status = useQuery({ queryKey: ['totp'], queryFn: () => api.get<TotpStatus>('/totp') })
  const [action, setAction] = useState<Action | null>(null)
  const [password, setPassword] = useState('')
  const [setup, setSetup] = useState<TotpSetup | null>(null)
  const [code, setCode] = useState('')
  const [codes, setCodes] = useState<string[] | null>(null)

  const refresh = () => qc.invalidateQueries({ queryKey: ['totp'] })
  const close = () => { setAction(null); setPassword(''); setSetup(null); setCode(''); run.reset(); confirm.reset() }
  const run = useMutation({
    mutationFn: async (a: Action) => {
      const body = { currentPassword: password }
      if (a === 'setup') setSetup(await api.post<TotpSetup>('/totp/setup', body))
      else if (a === 'renew') setCodes((await api.post<{ codes: string[] }>('/totp/recovery-codes', body)).codes)
      else await api.post('/totp/disable', body)
    },
    onSuccess: (_, a) => {
      if (a === 'setup') { setAction(null); setPassword(''); return }
      close(); refresh()
      toast.success(a === 'renew' ? 'Yedek kodlar yenilendi.' : 'Doğrulama uygulaması kapatıldı.')
    },
  })
  const confirm = useMutation({
    mutationFn: () => api.post<{ codes: string[] }>('/totp/confirm', { code }),
    onSuccess: (r) => { setCodes(r.codes); close(); refresh(); toast.success('Doğrulama uygulaması açıldı.') },
  })
  const submit = (fn: () => void) => (e: FormEvent) => { e.preventDefault(); fn() }

  return (
    <Card title="Doğrulama uygulaması" className="max-w-lg">
      <p className="text-sm muted">Girişte e-posta kodu yerine telefonunuzdaki uygulamanın ürettiği 6 haneli kod istenir. Google Authenticator ve Microsoft Authenticator gibi uygulamalarla çalışır.</p>
      {codes ? <RecoveryCodes codes={codes} onDone={() => setCodes(null)} /> : setup ? (
        <form className="mt-4 space-y-4" noValidate onSubmit={submit(() => confirm.mutate())}>
          <p className="text-sm"><b>1.</b> Karekodu telefonunuzdaki uygulamayla okutun.</p>
          <div className="w-fit rounded-2xl bg-white p-3"><QRCodeSVG value={setup.uri} size={184} marginSize={2} title="Doğrulama uygulaması karekodu" /></div>
          <p className="text-xs muted">Okutamıyorsanız uygulamaya bu anahtarı elle yazın: <code className="kbd break-all select-all" data-testid="totp-secret">{setup.secret.match(/.{1,4}/g)?.join(' ')}</code></p>
          <Field label="2. Uygulamada görünen 6 haneli kod" htmlFor="totp-code" error={confirm.isError ? fieldError(confirm.error, 'code') : undefined}>
            <input id="totp-code" className={cn('input', confirm.isError && 'input-error')} inputMode="numeric" autoComplete="one-time-code" maxLength={6} value={code}
              onChange={(e) => { setCode(e.target.value.replace(/\D/g, '')); confirm.reset() }} />
          </Field>
          <div className="flex gap-2">
            <button className="btn-primary" disabled={code.length !== 6 || confirm.isPending}>{confirm.isPending ? <Spinner /> : <ShieldCheck className="h-4 w-4" />} Doğrula ve aç</button>
            <button type="button" className="btn-secondary" onClick={close}>Vazgeç</button>
          </div>
        </form>
      ) : action ? (
        <form className="mt-4 space-y-4" noValidate onSubmit={submit(() => run.mutate(action))}>
          <p className="text-sm">{actionText[action].note}</p>
          <Field label="Mevcut parolanız" htmlFor="totp-password" error={run.isError ? fieldError(run.error, 'currentPassword') : undefined}>
            <input id="totp-password" type="password" autoComplete="current-password" autoFocus className={cn('input', run.isError && 'input-error')} value={password} onChange={(e) => { setPassword(e.target.value); run.reset() }} />
          </Field>
          <div className="flex gap-2">
            <button className={action === 'disable' ? 'btn-danger' : 'btn-primary'} disabled={!password || run.isPending}>{run.isPending && <Spinner />} {actionText[action].button}</button>
            <button type="button" className="btn-secondary" onClick={close}>Vazgeç</button>
          </div>
        </form>
      ) : (
        <QueryState query={status}>
          {(s) => s.enabled ? (
            <div className="mt-4 space-y-4">
              <p className="flex items-center gap-2 rounded-2xl bg-canvas-2 px-3 py-2.5 text-sm"><ShieldCheck className="h-5 w-5 shrink-0 text-teal" /><span><span className="block font-medium">Açık</span>
                <span className="block text-xs muted">{s.confirmedAt && `${fmt.date(s.confirmedAt)} tarihinden beri · `}{s.recoveryCodesLeft} yedek kod kaldı</span></span></p>
              {s.recoveryCodesLeft <= 2 && <Alert tone="warning">Yedek kodlarınız bitmek üzere. Yeni kod üretip saklayınız.</Alert>}
              <div className="flex flex-wrap gap-2">
                <button type="button" className="btn-secondary" onClick={() => setAction('renew')}>Yedek kodları yenile</button>
                <button type="button" className="btn-secondary" onClick={() => setAction('disable')}><ShieldOff className="h-4 w-4" /> Kapat</button>
              </div>
            </div>
          ) : <button type="button" className="btn-primary mt-4" onClick={() => setAction('setup')}><Smartphone className="h-4 w-4" /> Kurulumu başlat</button>}
        </QueryState>
      )}
    </Card>
  )
}

function RecoveryCodes({ codes, onDone }: { codes: string[]; onDone: () => void }) {
  const text = codes.join('\n')
  const copy = async () => {
    try { await navigator.clipboard.writeText(text); toast.success('Yedek kodlar kopyalandı.') }
    catch { toast.error('Kopyalanamadı. Kodları elle not ediniz.') }
  }
  const download = () => {
    const url = URL.createObjectURL(new Blob([`StajDesk yedek giriş kodları\nHer kod bir kez kullanılır.\n\n${text}\n`], { type: 'text/plain' }))
    const a = document.createElement('a')
    a.href = url
    a.download = 'stajdesk-yedek-kodlar.txt'
    a.click()
    URL.revokeObjectURL(url)
  }
  return (
    <div className="mt-4 space-y-4">
      <Alert tone="warning">Bu kodlar bir daha gösterilmez. Telefonunuz yanınızda değilken giriş için saklayınız; her kod bir kez kullanılır.</Alert>
      <ul className="grid gap-1.5 rounded-2xl bg-canvas-2 p-3 font-mono text-sm sm:grid-cols-2" aria-label="Yedek kodlar">{codes.map((c) => <li key={c}>{c}</li>)}</ul>
      <div className="flex flex-wrap gap-2">
        <button type="button" className="btn-secondary" onClick={copy}><Copy className="h-4 w-4" /> Kopyala</button>
        <button type="button" className="btn-secondary" onClick={download}><Download className="h-4 w-4" /> İndir</button>
        <button type="button" className="btn-primary" onClick={onDone}>Kodları sakladım</button>
      </div>
    </div>
  )
}
