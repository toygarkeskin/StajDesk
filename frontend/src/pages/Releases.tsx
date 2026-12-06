import { Sparkles, TrendingUp, Wrench } from 'lucide-react'
import { Badge, Card, EmptyState, PageHeader } from '@/components/ui'
import { APP_VERSION, compareVersions, withV } from '@/lib/version'
import data from '@/releases/releases.json'

interface Release { version: string; date: string; features: string[]; improvements: string[]; fixes: string[] }

const sections = [
  { key: 'features', title: 'Yenilikler', icon: Sparkles, tone: 'text-brand-600 dark:text-brand-400' },
  { key: 'improvements', title: 'İyileştirmeler', icon: TrendingUp, tone: 'text-sky-600 dark:text-sky-400' },
  { key: 'fixes', title: 'Düzeltmeler', icon: Wrench, tone: 'text-emerald-600 dark:text-emerald-400' },
] as const

/** "2026-12-06" → "6 Aralık 2026" (saat dilimi kaymasın diye gün/ay/yıl elle ayrıştırılır) */
function longDate(iso: string) {
  const [y, m, d] = iso.split('-').map(Number)
  return new Date(y, m - 1, d).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' })
}

/**
 * Sürüm Geçmişi: en yeniden eskiye. Kayıtlar src/releases/releases.json dosyasından gelir (tek kaynak);
 * en yeni kaydın sürümü uygulama sürümüyle (package.json) aynı olmak zorundadır, bu bir testle denetlenir.
 */
export default function Releases() {
  const list = [...(data.releases as Release[])].sort((a, b) => compareVersions(b.version, a.version) ?? 0)

  return (
    <div className="max-w-4xl">
      <PageHeader title="Sürüm Geçmişi" description="StajDesk'te hangi sürümde neyin değiştiğini buradan izleyebilirsiniz." />
      {list.length === 0 ? (
        <Card><EmptyState title="Henüz yayımlanmış sürüm kaydı yok" /></Card>
      ) : (
        <ol className="space-y-4" aria-label="Sürümler">
          {list.map((r, i) => (
            <li key={r.version}>
              <Card bodyClass="p-0">
                <article aria-labelledby={`rel-${r.version}`}>
                  <header className="flex flex-wrap items-center gap-x-3 gap-y-1.5 border-b border-ink-100 px-5 py-4 dark:border-line/70">
                    <h2 id={`rel-${r.version}`} className="font-display text-xl font-bold text-ink-900 dark:text-white">{withV(r.version)}</h2>
                    {i === 0 && <Badge tone="green" dot>Güncel sürüm</Badge>}
                    {r.version === APP_VERSION && <Badge tone="brand">Kullandığınız sürüm</Badge>}
                    <time dateTime={r.date} className="ml-auto text-sm muted">{longDate(r.date)}</time>
                  </header>
                  <div className="space-y-5 px-5 py-4">
                    {sections.map((s) => {
                      const items = r[s.key]
                      if (items.length === 0) return null // boş kategori gösterilmez
                      return (
                        <section key={s.key}>
                          <h3 className="mb-2 flex items-center gap-2 text-sm font-semibold text-ink-900 dark:text-white"><s.icon className={`h-4 w-4 ${s.tone}`} aria-hidden />{s.title}</h3>
                          <ul className="list-disc space-y-1.5 pl-6 text-sm leading-6 marker:text-ink-300 dark:marker:text-ink-600">
                            {items.map((t) => <li key={t}>{t}</li>)}
                          </ul>
                        </section>
                      )
                    })}
                  </div>
                </article>
              </Card>
            </li>
          ))}
        </ol>
      )}
    </div>
  )
}
