import { zodResolver } from '@hookform/resolvers/zod'
import { ArrowLeft, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router-dom'
import { z } from 'zod'
import { Logo } from '@/components/layout'
import { Field, Spinner } from '@/components/ui'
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
    <main className="flex min-h-screen flex-col justify-center px-5 py-10">
      <div className="mx-auto w-full max-w-sm">
        <Link to="/login" className="mb-8 inline-flex items-center gap-1.5 text-sm muted hover:text-ink-900 dark:hover:text-white"><ArrowLeft className="h-4 w-4" /> Girişe dön</Link>
        <div><Logo /></div>
        <h1 className="mt-6 text-2xl font-bold">Kayıt ol</h1>
        <p className="mt-1 text-sm muted">Kurumsal e-posta adresinizle hesap açın.</p>
        <form className="mt-8 space-y-4" onSubmit={handleSubmit(onSubmit)} noValidate>
          {formError && <div role="alert" className="rounded-lg border border-red-200 bg-red-50 px-3 py-2.5 text-sm text-red-700 dark:border-red-400/20 dark:bg-red-400/10 dark:text-red-300">{formError}</div>}
          {fields.map(([name, label, type, autoComplete]) => (
            <Field key={name} label={label} error={errors[name]?.message} htmlFor={name}>
              <input id={name} type={type} autoComplete={autoComplete} className={cn('input h-10', errors[name] && 'input-error')} {...register(name)} />
            </Field>
          ))}
          <button className="btn-primary h-10 w-full" disabled={isSubmitting}>{isSubmitting ? <Spinner /> : <UserPlus className="h-4 w-4" />} Kayıt ol</button>
        </form>
      </div>
    </main>
  )
}
