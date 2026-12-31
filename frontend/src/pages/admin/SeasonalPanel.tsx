import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Eye, EyeOff, Snowflake } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { Badge, Field, QueryState, Spinner, Toggle } from '@/components/ui'
import { api, errorMessage } from '@/lib/api'
import { fmt, toInputDateTime } from '@/lib/format'
import type { SeasonalTheme } from '@/lib/types'

function SeasonalForm({ s }: { s: SeasonalTheme }) {
  const qc = useQueryClient()
  const [endsAt, setEndsAt] = useState(toInputDateTime(s.endsAt))
  const save = useMutation({
    mutationFn: (body: { isActive: boolean; endsAt: string | null }) => api.put<SeasonalTheme>('/seasonal-theme', body),
    onSuccess: (r) => {
      qc.setQueryData(['seasonal-theme'], r)
      setEndsAt(toInputDateTime(r.endsAt))
      qc.invalidateQueries({ queryKey: ['public-theme'] })
      toast.success(r.isLive ? 'Yılbaşı görünümü açık.' : 'Yılbaşı görünümü kapalı.')
    },
    onError: (e) => toast.error(errorMessage(e)),
  })
  const toggle = (isActive: boolean) => {
    // Geçen yıldan kalan bitiş tarihi yeniden açmayı engellemesin
    const end = endsAt ? new Date(endsAt) : null
    save.mutate({ isActive, endsAt: end && (!isActive || end > new Date()) ? end.toISOString() : null })
  }
  // Anahtar isLive'ı gösterir: süresi dolan ayar kayıtta hâlâ "açık"tır ama görünüm kapanmıştır
  return (
    <div className="card max-w-2xl p-5 sm:p-6">
      <div className="flex flex-wrap items-center gap-3">
        <span className="grid h-11 w-11 shrink-0 place-items-center rounded-2xl bg-primary/14 text-primary"><Snowflake className="h-5 w-5" /></span>
        <div className="min-w-0 flex-1">
          <h2 className="text-base font-semibold">Yılbaşı görünümü</h2>
          <p className="text-xs muted">Kar, ışıklar ve kar örtüsü; giriş ekranı ve genel site dahil herkese görünür.</p>
        </div>
        {s.isLive ? <Badge tone="green"><Eye className="h-3 w-3" /> Yayında</Badge> : <Badge><EyeOff className="h-3 w-3" /> Kapalı</Badge>}
      </div>
      <div className="mt-5 space-y-5 border-t border-line pt-5">
        <Toggle checked={s.isLive} disabled={save.isPending} onChange={toggle} label="Yılbaşı görünümü açık" />
        <div className="flex flex-wrap items-end gap-3">
          <Field label="Bitiş tarihi (isteğe bağlı)" className="min-w-60 flex-1"><input type="datetime-local" className="input" value={endsAt} onChange={(e) => setEndsAt(e.target.value)} /></Field>
          <button className="btn-secondary" disabled={save.isPending || endsAt === toInputDateTime(s.endsAt)} onClick={() => save.mutate({ isActive: s.isLive, endsAt: endsAt ? new Date(endsAt).toISOString() : null })}>{save.isPending && <Spinner />} Tarihi kaydet</button>
        </div>
        <p className="text-xs muted">{s.isLive ? (s.endsAt ? `${fmt.dateTime(s.endsAt)} tarihinde kendiliğinden kapanır.` : 'Siz kapatana kadar açık kalır.') : 'Bitiş tarihi boşsa, açtıktan sonra siz kapatana kadar sürer.'} Açık ekranlara birkaç dakika içinde yansır.</p>
      </div>
    </div>
  )
}

export function SeasonalPanel() {
  const q = useQuery({ queryKey: ['seasonal-theme'], queryFn: () => api.get<SeasonalTheme>('/seasonal-theme') })
  return <QueryState query={q}>{(s) => <SeasonalForm s={s} />}</QueryState>
}
