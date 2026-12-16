import { zodResolver } from '@hookform/resolvers/zod'
import { ArrowLeft, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router-dom'
import { z } from 'zod'
import { Logo } from '@/components/layout'
import { AuthShell } from './AuthShell'
import { Alert, Field, Spinner } from '@/components/ui'
import { api, ApiError } from '@/lib/api'
import { cn } from '@/lib/utils'

const schema = z.object({
  firstName: z.string().trim().min(1, 'Adınızı giriniz.').max(60),
  lastName: z.string().trim().min(1, 'Soyadınızı giriniz.').max(60),
  email: z.string().trim().min(1, 'E-posta adresinizi giriniz.').email('Geçerli bir e-posta adresi giriniz.'),
  password: z.string().min(10, 'Parola en az 10 karakter olmalı.').regex(/[A-ZÇĞİÖŞÜ]/, 'En az bir büyük harf giriniz.')
    .regex(/[a-zçğıöşü]/, 'En az bir küçük harf giriniz.').regex(/[0-9]/, 'En az bir rakam giriniz.'),
})
type Values = z.infer<typeof schema>

const fields = [
  ['firstName', 'Ad', 'text', 'given-name'], ['lastName', 'Soyad', 'text', 'family-name'],
  ['email', 'E-posta', 'email', 'username'], ['password', 'Parola', 'password', 'new-password'],
] as const

export default function Register() {
  const nav = useNavigate()
  const [formError, setFormError] = useState<string | null>(null)
  const { register, handleSubmit, formState: { errors, isSubmitting } } = useForm<Values>({ resolver: zodResolver(schema), mode: 'onTouched' })

  const onSubmit = async (v: Values) => {
    setFormError(null)
    try {
      await api.post('/auth/register', v)
      nav('/login', { replace: true })
    } catch (e) {
      setFormError(e instanceof ApiError ? e.message : 'Kayıt yapılamadı.')
    }
  }

  return (
    <AuthShell headline={<>Ekibe<br />dijital <span className="text-[#53d9bd]">adım.</span></>} lead="Kurumsal e-posta adresinizle hesabınızı açın; talepleriniz, onaylarınız ve ekibiniz tek alanda.">
        <Link to="/login" className="group mb-8 inline-flex items-center gap-2 rounded-full border border-line bg-surface py-1.5 pr-4 pl-3 text-xs font-semibold muted hover:border-primary hover:text-primary"><ArrowLeft className="h-3.5 w-3.5 transition-transform group-hover:-translate-x-1" /> Girişe dön</Link>
        <div className="lg:hidden"><Logo /></div>
        <h2 className="mt-6 text-[34px] leading-tight font-bold">Kayıt ol</h2>
        <p className="mt-1 text-sm muted">Kurumsal e-posta adresinizle hesap açın.</p>
        <form className="mt-8 space-y-4" onSubmit={handleSubmit(onSubmit)} noValidate>
          {formError && <Alert>{formError}</Alert>}
          {fields.map(([name, label, type, autoComplete]) => (
            <Field key={name} label={label} error={errors[name]?.message} htmlFor={name}>
              <input id={name} type={type} autoComplete={autoComplete} className={cn('input !h-12', errors[name] && 'input-error')} {...register(name)} />
            </Field>
          ))}
          <button className="btn-primary !h-12 w-full" disabled={isSubmitting}>{isSubmitting ? <Spinner /> : <UserPlus className="h-4 w-4" />} Kayıt ol</button>
        </form>
    </AuthShell>
  )
}
