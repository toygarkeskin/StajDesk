import { zodResolver } from '@hookform/resolvers/zod'
import { ArrowLeft, Eye, EyeOff, Compass, KeyRound, LogIn, Route, ShieldCheck, Workflow } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { z } from 'zod'
import { Logo } from '@/components/layout'
import { AuthShell } from './AuthShell'
import { Alert, Field, Spinner } from '@/components/ui'
import { api, ApiError } from '@/lib/api'
import { loginWithPasskey, passkeyErrorMessage, passkeySupported } from '@/lib/passkey'
import type { AuthResponse, LoginChallenge, LoginResult } from '@/lib/types'
import { cn } from '@/lib/utils'
import { useAuth } from '@/store/auth'
import { AppCodeStep } from './AppCodeStep'
import { CodeStep } from './CodeStep'

const schema = z.object({
  email: z.string().trim().min(1, 'E-posta adresinizi giriniz.').email('Geçerli bir e-posta adresi giriniz.'),
  password: z.string().min(1, 'Parolanızı giriniz.'),
})
type Values = z.infer<typeof schema>

const demo = [
  ['Çalışan', 'calisan@devoplus.local'], ['Departman müdürü', 'mudur@devoplus.local'], ['IT destek', 'it.destek@devoplus.local'],
  ['İK uzmanı', 'ik.uzman@devoplus.local'], ['Super Admin', 'superadmin@devoplus.local'], ['CEO', 'ceo@devoplus.local'],
  ['Mağaza yöneticisi', 'magaza.yonetici@devoplus.local'], ['İlk giriş (parola belirleme)', 'yeni.personel@devoplus.local'],
]

export default function Login() {
  const { user, setSession, bootstrapping } = useAuth()
  const nav = useNavigate()
  const location = useLocation() as { state?: { from?: string } }
  const [show, setShow] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)
  const [challenge, setChallenge] = useState<LoginChallenge | null>(null)
  const [passkeyBusy, setPasskeyBusy] = useState(false)
  const [canRegister, setCanRegister] = useState(false)
  const [showDemo, setShowDemo] = useState(false)
  const [demoLogin, setDemoLogin] = useState(false)
  const [demoBusy, setDemoBusy] = useState(false)
  useEffect(() => {
    api.get<{ enabled: boolean; demoAccounts: boolean; demoLogin?: boolean }>('/auth/register')
      .then((r) => { setCanRegister(r.enabled); setShowDemo(r.demoAccounts); setDemoLogin(r.demoLogin ?? false) })
      .catch(() => { setCanRegister(false); setShowDemo(false); setDemoLogin(false) })
  }, [])
  const { register, handleSubmit, setValue, formState: { errors, isSubmitting } } = useForm<Values>({ resolver: zodResolver(schema), mode: 'onTouched' })

  if (!bootstrapping && user) return <Navigate to={user.mustChangePassword ? '/set-password' : location.state?.from ?? '/'} replace />

  const finish = (res: AuthResponse) => {
    setSession(res)
    nav(res.user.mustChangePassword ? '/set-password' : location.state?.from ?? '/', { replace: true })
  }

  const onSubmit = async (v: Values) => {
    setFormError(null)
    try {
      const res = await api.post<LoginResult>('/auth/login', v)
      if (res.requiresCode && res.challenge) setChallenge(res.challenge)
      else if (res.auth) finish(res.auth)
    } catch (e) {
      setFormError(e instanceof ApiError ? e.message : 'Giriş yapılamadı.')
    }
  }

  const onDemo = async () => {
    setFormError(null)
    setDemoBusy(true)
    try {
      finish(await api.post<AuthResponse>('/auth/demo'))
    } catch (e) {
      setFormError(e instanceof ApiError ? e.message : 'Demo açılamadı.')
    } finally {
      setDemoBusy(false)
    }
  }

  const onPasskey = async () => {
    setFormError(null)
    setPasskeyBusy(true)
    try {
      finish(await loginWithPasskey())
    } catch (e) {
      setFormError(e instanceof ApiError ? e.message : passkeyErrorMessage(e))
    } finally {
      setPasskeyBusy(false)
    }
  }

  return (
    <AuthShell headline={<>Tüm iş süreçleriniz,<br />tek bir <span className="text-[#ffb45b]">akışta.</span></>}
      lead="Destek talepleri, onay akışları, envanter ve kurum içi iletişim — rolünüze göre kişiselleştirilmiş tek çalışma alanında."
      points={[
        { icon: <Route className="h-4 w-4" />, text: 'GLPI yaklaşımıyla akıllı yönlendirilen destek talepleri' },
        { icon: <Workflow className="h-4 w-4" />, text: '40+ departman uygulaması, çok adımlı onay akışları' },
        { icon: <ShieldCheck className="h-4 w-4" />, text: 'Rol ve yetki tabanlı güvenli erişim' },
      ]}>
          <Link to="/welcome" className="group mb-8 inline-flex items-center gap-2 rounded-full border border-line bg-surface py-1.5 pr-4 pl-3 text-xs font-semibold muted hover:border-primary hover:text-primary"><ArrowLeft className="h-3.5 w-3.5 transition-transform group-hover:-translate-x-1" /> Tanıtım sayfası</Link>
          <div className="lg:hidden"><Logo /></div>
          <h2 className="mt-6 text-[34px] leading-tight font-bold">{challenge ? 'Giriş doğrulama' : 'Çalışan girişi'}</h2>
          <p className="mt-1 text-sm muted">{challenge ? `Hesabınızın güvenliği için ${challenge.usesApp ? 'doğrulama uygulamanızdaki' : 'e-postanıza gelen'} kodu giriniz.` : 'Kurumsal e-posta adresiniz ve parolanızla giriş yapınız.'}</p>

          {challenge?.usesApp ? <AppCodeStep key={challenge.challengeId} challenge={challenge} onSuccess={finish} onBack={() => { setChallenge(null); setValue('password', '') }} /> : challenge ? <CodeStep key={challenge.challengeId} challenge={challenge} onSuccess={finish} onBack={() => { setChallenge(null); setValue('password', '') }} /> : <>

          <form className="mt-8 space-y-4" onSubmit={handleSubmit(onSubmit)} noValidate>
            {formError && <Alert>{formError}</Alert>}
            {demoLogin && (
              <section className="card-tint p-4" aria-label="Demo girişi">
                <button type="button" className="btn-primary !h-12 w-full" disabled={isSubmitting || passkeyBusy || demoBusy} onClick={onDemo}>
                  {demoBusy ? <Spinner /> : <Compass className="h-4 w-4" />} Demo olarak gez
                </button>
                <p className="mt-3 text-xs muted">Parola gerekmez. Örnek bir çalışanın ekranlarını gezersiniz, hiçbir şeyi değiştiremezsiniz. Tüm kişiler ve kayıtlar kurgusaldır.</p>
                <p className="mt-2 text-xs muted"><b>Gizlilik:</b> Sizden bilgi istenmez ve IP adresiniz StajDesk veritabanına yazılmaz; sunucunun ve ağ sağlayıcısının güvenlik günlüklerinde görünebilir. Oturum için yalnızca zorunlu bir çerez kullanılır.</p>
              </section>
            )}
            <Field label="E-posta" error={errors.email?.message} htmlFor="email">
              <input id="email" type="email" autoComplete="username" className={cn('input !h-12', errors.email && 'input-error')} placeholder="ad.soyad@devoplus.local" {...register('email')} />
            </Field>
            <Field label="Parola" error={errors.password?.message} htmlFor="password">
              <div className="relative">
                <input id="password" type={show ? 'text' : 'password'} autoComplete="current-password" className={cn('input !h-12 pr-11', errors.password && 'input-error')} {...register('password')} />
                <button type="button" className="absolute top-1/2 right-2 -translate-y-1/2 cursor-pointer rounded-full p-2 text-muted hover:bg-canvas-2 hover:text-fg" onClick={() => setShow((v) => !v)} aria-label={show ? 'Parolayı gizle' : 'Parolayı göster'}>
                  {show ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                </button>
              </div>
            </Field>
            <button className={cn(demoLogin ? 'btn-secondary' : 'btn-primary', '!h-12 w-full')} disabled={isSubmitting}>{isSubmitting ? <Spinner /> : <LogIn className="h-4 w-4" />} Giriş yap</button>
            {passkeySupported() && (
              <button type="button" className="btn-secondary !h-12 w-full" disabled={isSubmitting || passkeyBusy} onClick={onPasskey}>
                {passkeyBusy ? <Spinner /> : <KeyRound className="h-4 w-4" />} Passkey ile giriş yap
              </button>
            )}
            {canRegister
              ? <p className="text-center text-xs muted">Hesabınız yok mu? <Link to="/register" className="font-bold text-primary underline underline-offset-4">Kayıt olun</Link></p>
              : <p className="text-center text-xs muted">Hesabınız yoksa İnsan Kaynakları ile iletişime geçiniz. Dışarıdan kayıt yapılamaz.</p>}
          </form>

          {showDemo && (
            <details className="card-tint mt-8 p-4 text-xs">
              <summary className="cursor-pointer font-display font-semibold">Demo hesapları</summary>
              <p className="mt-2 muted">Tüm demo hesaplarının parolası <code className="kbd">.env</code> dosyasındaki <code className="kbd">SEED_DEFAULT_PASSWORD</code> değeridir.</p>
              <div className="mt-3 grid gap-1.5">
                {demo.map(([label, email]) => (
                  <button key={email} type="button" className="flex cursor-pointer items-center justify-between gap-3 rounded-xl px-2.5 py-1.5 text-left hover:bg-surface" onClick={() => setValue('email', email, { shouldValidate: true })}>
                    <span className="font-semibold">{label}</span><span className="truncate muted">{email}</span>
                  </button>
                ))}
              </div>
            </details>
          )}
          </>}
    </AuthShell>
  )
}
