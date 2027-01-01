import { ArrowLeft, ShieldCheck, Smartphone } from 'lucide-react'
import { useState } from 'react'
import { Alert, Field, Spinner } from '@/components/ui'
import { api, ApiError } from '@/lib/api'
import type { AuthResponse, LoginChallenge } from '@/lib/types'
import { OtpInput } from './CodeStep'

/** Giriş 2. adım: doğrulama uygulamasındaki kod ya da telefon yanında değilse yedek kod. */
export function AppCodeStep({ challenge, onBack, onSuccess }: { challenge: LoginChallenge; onBack: () => void; onSuccess: (r: AuthResponse) => void }) {
  const [recovery, setRecovery] = useState(false)
  const [code, setCode] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [fatal, setFatal] = useState(false)
  const [busy, setBusy] = useState(false)
  const ready = recovery ? code.replace(/[\s-]/g, '').length === 16 : code.length === challenge.codeLength

  const verify = async (value: string) => {
    if (busy || fatal) return
    setBusy(true); setError(null)
    try {
      onSuccess(await api.post<AuthResponse>('/auth/login/verify', { challengeId: challenge.challengeId, code: value.trim() }))
    } catch (e) {
      const err = e instanceof ApiError ? e : null
      setError(err?.errors?.code?.[0] ?? err?.message ?? 'Kod doğrulanamadı.')
      if (err && ['CODE_EXPIRED', 'TOO_MANY_ATTEMPTS'].includes(err.code ?? '')) setFatal(true)
      setCode('')
    } finally { setBusy(false) }
  }

  return (
    <div className="mt-8 space-y-5">
      <div className="card-tint flex gap-3 p-4">
        <span className="grid h-11 w-11 shrink-0 animate-pop place-items-center rounded-[14px_14px_14px_4px] bg-primary text-on-primary"><Smartphone className="h-5 w-5" /></span>
        <div className="text-sm">
          <div className="font-display font-semibold">{recovery ? 'Yedek kodunuzu girin' : 'Doğrulama uygulamanızı açın'}</div>
          <div className="muted">{recovery ? 'Kurulumda sakladığınız kodlardan birini yazın. Her kod bir kez kullanılır.' : `StajDesk için görünen ${challenge.codeLength} haneli kodu yazın.`}</div>
        </div>
      </div>
      <form noValidate onSubmit={(e) => { e.preventDefault(); if (ready) verify(code) }} className="space-y-4">
        {error && <Alert>{error}</Alert>}
        {recovery
          ? <Field label="Yedek kod" htmlFor="recovery-code"><input id="recovery-code" className="input !h-12 font-mono" autoComplete="off" autoCapitalize="characters" spellCheck={false} autoFocus maxLength={24} placeholder="XXXX-XXXX-XXXX-XXXX" disabled={busy || fatal} value={code} onChange={(e) => setCode(e.target.value)} /></Field>
          : <OtpInput length={challenge.codeLength} value={code} onChange={setCode} onComplete={verify} disabled={busy || fatal} invalid={!!error && !fatal} />}
        {fatal
          ? <button type="button" className="btn-primary !h-12 w-full" onClick={onBack}><ArrowLeft className="h-4 w-4" /> Yeniden giriş yap</button>
          : <button className="btn-primary !h-12 w-full" disabled={busy || !ready}>{busy ? <Spinner /> : <ShieldCheck className="h-4 w-4" />} Doğrula ve giriş yap</button>}
      </form>
      <div className="flex items-center justify-between text-xs">
        <button type="button" className="inline-flex items-center gap-1 muted hover:text-fg" onClick={onBack}><ArrowLeft className="h-3.5 w-3.5" /> Farklı hesapla giriş</button>
        {!fatal && <button type="button" className="font-semibold text-primary hover:underline" onClick={() => { setRecovery(!recovery); setCode(''); setError(null) }}>{recovery ? 'Uygulama koduyla gir' : 'Telefonum yanımda değil'}</button>}
      </div>
      {recovery && <p className="text-xs muted">Yedek kodunuz da yoksa IT birimine başvurunuz; parolanız sıfırlanınca doğrulama uygulaması da kapanır.</p>}
    </div>
  )
}
