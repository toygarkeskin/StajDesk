import { Sparkles, TrendingUp, Wrench } from 'lucide-react'
import { Badge, Card, EmptyState, PageHeader } from '@/components/ui'
import { APP_VERSION, compareVersions, withV } from '@/lib/version'
import data from '@/releases/releases.json'

interface Release { version: string; date: string; features: string[]; improvements: string[]; fixes: string[] }

const sections = [
  { key: 'features', title: 'Yenilikler', icon: Sparkles, tone: 'text-primary' },
  { key: 'improvements', title: 'İyileştirmeler', icon: TrendingUp, tone: 'text-amber-fg' },
  { key: 'fixes', title: 'Düzeltmeler', icon: Wrench, tone: 'text-teal-fg' },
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
      <PageHeader eyebrow="Günlük" title="Sürüm Geçmişi" description="StajDesk'te hangi sürümde neyin değiştiğini buradan izleyebilirsiniz." />
      {list.length === 0 ? (
        <Card><EmptyState title="Henüz yayımlanmış sürüm kaydı yok" /></Card>
      ) : (
        <ol className="relative space-y-6 border-l-2 border-line pl-5 sm:pl-8" aria-label="Sürümler">
          {list.map((r, i) => (
            <li key={r.version} data-reveal className="relative">
              <span aria-hidden className={`absolute top-6 -left-[29px] h-4 w-4 rounded-full border-4 border-canvas sm:-left-[41px] ${i === 0 ? 'bg-teal' : 'bg-primary'}`} />
              <Card bodyClass="p-0">
                <article aria-labelledby={`rel-${r.version}`}>
                  <header className="flex flex-wrap items-center gap-x-3 gap-y-1.5 border-b border-line px-5 py-4">
                    <h2 id={`rel-${r.version}`} className="font-display text-xl font-bold text-fg">{withV(r.version)}</h2>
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
                          <h3 className="mb-2 flex items-center gap-2 text-sm font-semibold text-fg"><s.icon className={`h-4 w-4 ${s.tone}`} aria-hidden />{s.title}</h3>
                          <ul className="list-disc space-y-1.5 pl-6 text-sm leading-6 marker:text-primary">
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
