import { useQuery } from '@tanstack/react-query'
import { ArrowDown, ArrowRight, ArrowUpRight, ChevronLeft, ChevronRight, CloudRain, Cloud, CloudSun, Coins, DollarSign, Euro, Plus, Snowflake, Sun, Zap, CloudFog } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Logo } from '@/components/layout'
import { Skeleton } from '@/components/ui'
import { api } from '@/lib/api'
import { employmentLabel, fmt } from '@/lib/format'
import { CountUp } from '@/components/CountUp'
import type { Banner, MarketData, PublicHome, Weather } from '@/lib/types'
import { cn } from '@/lib/utils'

const themes: Record<string, string> = {
  crimson: 'from-[#2c2d6b] via-[#4a4bcb] to-[#7c6cf0]',
  midnight: 'from-[#0d1320] via-[#17243b] to-[#2b3a63]',
  sunset: 'from-[#3b2f63] via-[#8a4f7d] to-[#d98f4e]',
  ocean: 'from-[#0f3550] via-[#146e78] to-[#19a88c]',
}

function WeatherIcon({ code, className }: { code: number; className?: string }) {
  const I = code === 0 || code === 1 ? Sun : code === 2 ? CloudSun : code === 3 ? Cloud : code >= 45 && code <= 48 ? CloudFog : code >= 71 && code <= 86 && code !== 80 && code !== 81 && code !== 82 ? Snowflake : code >= 95 ? Zap : CloudRain
  return <I className={className} />
}

function BannerSlider({ banners }: { banners: Banner[] }) {
  const [i, setI] = useState(0)
  useEffect(() => {
    if (banners.length < 2) return
    const t = setInterval(() => setI((x) => (x + 1) % banners.length), 7000)
    return () => clearInterval(t)
  }, [banners.length])
  if (banners.length === 0) return null
  const b = banners[i]
  return (
    <section className={cn('relative overflow-hidden rounded-[32px_32px_32px_8px] bg-linear-to-br text-white', themes[b.theme] ?? themes.crimson)} aria-roledescription="carousel">
      {b.imageUrl && <img src={b.imageUrl} alt="" className="absolute inset-0 h-full w-full object-cover opacity-30" />}
      <div aria-hidden className="dot-grid absolute inset-0 text-white/40 [mask-image:linear-gradient(90deg,transparent_30%,#000)]" />
      <div aria-hidden className="float-a absolute top-10 right-[8%] hidden h-48 w-48 rounded-[52px_52px_52px_14px] border-[18px] border-white/15 md:block" />
      <div aria-hidden className="float-b absolute right-[22%] bottom-16 hidden h-20 w-20 rounded-full bg-[#ffb45b] md:block" />
      <div className="relative grid min-h-[380px] content-end gap-6 p-7 pb-24 sm:p-14 sm:pb-24 md:min-h-[520px]">
        <div key={b.id} className="stagger max-w-4xl">
          <span className="inline-flex items-center gap-2 text-xs font-bold tracking-[0.2em] text-white/80 uppercase"><i className="h-px w-8 bg-[#ffb45b]" />Devoplus · Dijital çalışma alanı</span>
          <h1 className="mt-4 font-display text-[40px] leading-[1.02] font-bold break-words text-white sm:text-6xl lg:text-7xl">{b.title}</h1>
          {b.subtitle && <p className="mt-5 max-w-xl text-base leading-7 text-white/85 sm:text-lg">{b.subtitle}</p>}
          <div>
            {b.linkUrl && (
              b.linkUrl.startsWith('/')
                ? <Link to={b.linkUrl} className="btn mt-7 !h-12 bg-white px-6 text-[#17243b] hover:bg-[#ffb45b]">{b.linkText ?? 'Detaylar'} <ArrowRight className="h-4 w-4" /></Link>
                : <a href={b.linkUrl} className="btn mt-7 !h-12 bg-white px-6 text-[#17243b] hover:bg-[#ffb45b]">{b.linkText ?? 'Detaylar'} <ArrowRight className="h-4 w-4" /></a>
            )}
          </div>
        </div>
      </div>
      {banners.length > 1 && (
        <div className="absolute inset-x-7 bottom-7 flex items-center gap-4 sm:inset-x-14">
          <div className="flex flex-1 gap-2">{banners.map((x, n) => <button key={x.id} onClick={() => setI(n)} aria-label={`${n + 1}. banner`} aria-current={n === i || undefined} className="group h-6 max-w-24 flex-1 cursor-pointer"><span className={cn('block h-1 rounded-full transition-all', n === i ? 'bg-[#ffb45b]' : 'bg-white/30 group-hover:bg-white/60')} /></button>)}</div>
          <button className="grid h-11 w-11 cursor-pointer place-items-center rounded-full border border-white/30 hover:bg-white hover:text-[#17243b]" onClick={() => setI((i - 1 + banners.length) % banners.length)} aria-label="Önceki"><ChevronLeft className="h-4 w-4" /></button>
          <button className="grid h-11 w-11 cursor-pointer place-items-center rounded-full border border-white/30 hover:bg-white hover:text-[#17243b]" onClick={() => setI((i + 1) % banners.length)} aria-label="Sonraki"><ChevronRight className="h-4 w-4" /></button>
        </div>
      )}
    </section>
  )
}

function MarketStrip() {
  const market = useQuery({ queryKey: ['public-market'], queryFn: () => api.get<MarketData>('/public/market'), refetchInterval: 5 * 60_000 })
  const [city, setCity] = useState('istanbul')
  const weather = useQuery({ queryKey: ['public-weather', city], queryFn: () => api.get<Weather | null>('/public/weather', { city }), refetchInterval: 10 * 60_000 })
  const icon = { USD: DollarSign, EUR: Euro, GRAM: Coins } as Record<string, typeof DollarSign>
  return (
    <section data-reveal className="grid gap-4 lg:grid-cols-[1.15fr_1fr]">
      <div className="card-ink p-6 sm:p-7">
        <div className="mb-4 flex items-center justify-between gap-3">
          <h2 className="flex items-center gap-2 text-base font-semibold"><i className="h-2 w-2 rounded-full bg-[#53d9bd]" />Piyasalar</h2>
          <span className="text-[11px] muted">{market.data ? `Güncelleme ${fmt.time(market.data.fetchedAt)}` : ''}</span>
        </div>
        <div className="flex flex-wrap gap-px overflow-hidden rounded-2xl bg-white/12">
          {market.isLoading && [0, 1, 2].map((n) => <Skeleton key={n} className="h-24 min-w-32 flex-1 !rounded-none" />)}
          {market.data?.rates.map((r) => {
            const I = icon[r.code] ?? Coins
            return (
              <div key={r.code} className="min-w-32 flex-1 bg-dock p-4" title={r.source}>
                <div className="flex items-center gap-2 text-xs muted"><I className="h-3.5 w-3.5 text-[#ffb45b]" /> {r.name}</div>
                <div className="mt-2 font-display text-[26px] leading-none font-bold text-white">{fmt.money(r.value)}</div>
                <div className="mt-2 truncate text-[10px] muted">{r.source}</div>
              </div>
            )
          })}
        </div>
        {market.data?.errors.map((e) => <p key={e} className="mt-3 text-xs text-[#ffb45b]">{e}</p>)}
        {market.error && <p className="mt-3 text-xs text-[#ffb45b]">Piyasa verisi şu anda alınamıyor.</p>}
      </div>
      <div className="card-tint p-6 sm:p-7">
        <div className="mb-4 flex items-center justify-between gap-3">
          <h2 className="text-base font-semibold">Hava Durumu</h2>
          <select className="input !h-9 !w-36 !rounded-full text-xs" value={city} onChange={(e) => setCity(e.target.value)} aria-label="Şehir">
            <option value="istanbul">İstanbul</option><option value="ankara">Ankara</option><option value="izmir">İzmir</option><option value="adana">Adana</option>
          </select>
        </div>
        {weather.isLoading && <Skeleton className="h-24" />}
        {weather.data === null && <p className="text-sm muted">Hava durumu verisi şu anda alınamıyor.</p>}
        {weather.data && (
          <div>
            <div className="flex items-center gap-4">
              <WeatherIcon code={weather.data.code} className="h-14 w-14 text-amber" />
              <div>
                <div className="font-display text-5xl leading-none font-bold">{Math.round(weather.data.temperature)}°</div>
                <div className="mt-1.5 text-xs muted">{weather.data.description} · Nem %{weather.data.humidity} · Rüzgâr {Math.round(weather.data.wind ?? 0)} km/s</div>
              </div>
            </div>
            <div className="mt-4 flex gap-2 overflow-x-auto no-scrollbar">
              {weather.data.days.slice(1).map((d) => (
                <div key={d.date} className="min-w-16 flex-1 rounded-full bg-surface px-2 py-2.5 text-center">
                  <div className="text-[11px] capitalize muted">{fmt.weekday(d.date).slice(0, 3)}</div>
                  <WeatherIcon code={d.code} className="mx-auto my-1 h-5 w-5 text-primary" />
                  <div className="text-xs font-bold">{Math.round(d.max)}° <span className="font-normal muted">{Math.round(d.min)}°</span></div>
                </div>
              ))}
            </div>
            <div className="mt-3 text-[10px] muted">Kaynak: {weather.data.source}</div>
          </div>
        )}
      </div>
    </section>
  )
}

const YEAR = new Date().getFullYear()

export default function Landing() {
  // Canlı akış: yönetimde yapılan değişiklikler (banner, haber, ilan, etkinlik) sayfa açıkken en geç 1 dk içinde görünür.
  // Sunucu önbelleği içerik değişince temizlenir; yenileme sırasında mevcut içerik ekranda kalır.
  const home = useQuery({ queryKey: ['public-home'], queryFn: () => api.get<PublicHome>('/public/home'), refetchInterval: 60_000 })
  const d = home.data
  const stats = d ? [
    { label: 'Çalışan', value: d.stats.employees },
    { label: 'Mağaza', value: d.stats.stores },
    { label: 'Şehir', value: d.stats.cities },
    { label: 'Merkez birim', value: d.stats.headOfficeDepartments },
  ] : []

  const head = (no: string, title: string, lead?: string) => (
    <div data-reveal className="mb-8 flex flex-wrap items-end gap-x-6 gap-y-2 border-b border-line pb-4">
      <span aria-hidden className="font-display text-sm font-bold text-primary">{no}</span>
      <h2 className="text-3xl font-bold sm:text-5xl">{title}</h2>
      {lead && <p className="ml-auto muted">{lead}</p>}
    </div>
  )

  return (
    <div className="workspace-bg min-h-screen">
      <header className="sticky top-0 z-20 px-3 pt-3 sm:px-6">
        <div className="mx-auto flex h-16 max-w-7xl items-center gap-4 rounded-full border border-line bg-surface/85 pr-2 pl-4 shadow-soft backdrop-blur-xl">
          <Logo />
          <nav className="mx-auto hidden items-center gap-1 text-sm font-semibold md:flex" aria-label="Site menüsü">
            {[['#kurumsal', 'Kurumsal'], ['#haberler', 'Haberler'], ['#etkinlikler', 'Etkinlikler'], ['#kariyer', 'Kariyer']].map(([href, label]) => (
              <a key={href} href={href} className="rounded-full px-4 py-2 text-muted transition-colors hover:bg-canvas-2 hover:text-fg">{label}</a>
            ))}
          </nav>
          <Link to="/login" className="btn-primary ml-auto md:ml-0">Portala Git <ArrowRight className="h-4 w-4" /></Link>
        </div>
      </header>

      <main className="mx-auto max-w-7xl space-y-24 px-4 py-6 sm:px-6">
        <div className="space-y-4">
          {home.isLoading ? <Skeleton className="h-[520px] !rounded-[32px]" /> : <BannerSlider banners={d?.banners ?? []} />}
          <MarketStrip />
        </div>

        <section id="kurumsal">
          <div className="grid gap-10 lg:grid-cols-[1.4fr_1fr] lg:items-end">
            <div data-reveal>
              <span className="eyebrow">Hakkımızda</span>
              <h2 className="mt-3 text-4xl leading-[1.05] font-bold sm:text-6xl">Perakendede insan odaklı <span className="text-primary">dijital dönüşüm</span></h2>
            </div>
            <div data-reveal style={{ '--i': 1 } as React.CSSProperties}>
              <p className="text-base leading-8 muted">
                Devoplus; merkez ofisi, bölge yönetimleri ve Türkiye genelindeki mağazalarıyla müşterilerine ulaşan bir perakende ve teknoloji şirketidir.
                StajDesk, tüm çalışanlarımızın destek taleplerini, onay süreçlerini ve kurum içi iletişimini tek bir güvenli portalda bir araya getirir.
              </p>
              <div className="mt-6 flex flex-wrap gap-3">
                <Link to="/login" className="btn-dark !h-12 px-6">Çalışan Girişi</Link>
                <a href="#kariyer" className="btn-secondary !h-12 px-6">Açık Pozisyonlar <ArrowDown className="h-4 w-4" /></a>
              </div>
            </div>
          </div>
          <div className="mt-12 grid grid-cols-2 border-t-2 border-fg lg:grid-cols-4">
            {home.isLoading && [0, 1, 2, 3].map((n) => <Skeleton key={n} className="m-2 h-28" />)}
            {stats.map((s, i) => (
              <div data-reveal key={s.label} style={{ '--i': i } as React.CSSProperties} className="border-b border-line py-6 pr-4 lg:border-r lg:border-b-0 lg:pl-5 lg:first:pl-0 lg:last:border-r-0">
                <div className="font-display text-5xl font-bold sm:text-6xl"><CountUp value={s.value} /></div>
                <div className="mt-1 text-sm font-semibold muted">{s.label}</div>
              </div>
            ))}
          </div>
        </section>

        <section id="haberler">
          {head('01', 'Haberler ve duyurular')}
          <div className="grid gap-x-10 lg:grid-cols-2">
            {d?.news[0] && (
              <article data-reveal className="card-ink flex flex-col justify-end p-7 sm:p-10 lg:row-span-6">
                <div className="text-xs font-bold tracking-[0.18em] text-[#ffb45b] uppercase">{fmt.date(d.news[0].publishAt)}</div>
                <h3 className="mt-3 text-3xl leading-tight font-bold sm:text-4xl">{d.news[0].title}</h3>
                <p className="mt-4 text-sm leading-7 muted">{d.news[0].body}</p>
              </article>
            )}
            {d?.news.slice(1).map((n, i) => (
              <article data-reveal key={n.id} style={{ '--i': i } as React.CSSProperties} className="group flex gap-5 border-b border-line py-6 first:pt-0">
                <span aria-hidden className="font-display text-3xl font-bold text-line transition-colors group-hover:text-primary">{String(i + 2).padStart(2, '0')}</span>
                <div className="min-w-0">
                  <div className="text-xs font-semibold muted">{fmt.date(n.publishAt)}</div>
                  <h3 className="mt-1 text-xl font-bold">{n.title}</h3>
                  <p className="mt-1.5 text-sm leading-6 muted">{n.summary}</p>
                </div>
              </article>
            ))}
            {d?.news.length === 0 && <p className="muted">Yayında haber bulunmuyor.</p>}
          </div>
        </section>

        {(d?.events.length ?? 0) > 0 && (
          <section id="etkinlikler">
            {head('02', 'Yaklaşan etkinlikler')}
            <ol className="relative grid gap-x-6 gap-y-10 before:absolute before:top-[7px] before:right-0 before:left-0 before:hidden before:h-0.5 before:bg-line sm:grid-cols-2 lg:grid-cols-4 lg:before:block">
              {d?.events.map((e, i) => (
                <li data-reveal="scale" key={e.id} style={{ '--i': i } as React.CSSProperties} className="relative">
                  <span aria-hidden className="block h-4 w-4 rotate-45 rounded-[5px] border-[3px] border-primary bg-canvas" />
                  <div className="mt-4 font-display text-5xl leading-none font-bold">{new Date(e.startsAt).getDate()}</div>
                  <div className="mt-1 text-xs font-bold text-primary">{fmt.dateTime(e.startsAt)}</div>
                  <h3 className="mt-3 text-lg font-semibold">{e.title}</h3>
                  <p className="mt-1 text-sm muted">{e.location}</p>
                </li>
              ))}
            </ol>
          </section>
        )}

        <section id="kariyer">
          {head('03', 'Açık pozisyonlar', 'Ekibimize katılın.')}
          <div>
            {d?.jobs.map((j, i) => (
              <details data-reveal key={j.id} style={{ '--i': i } as React.CSSProperties} className="group mb-3 rounded-[24px] border border-line bg-surface px-5 py-5 transition-colors open:border-primary sm:px-7">
                <summary className="flex cursor-pointer list-none items-center gap-4">
                  <span className="min-w-0 flex-1">
                    <span className="block font-display text-xl font-bold sm:text-2xl">{j.title}</span>
                    <span className="mt-1 block text-sm muted">{j.department?.name ?? 'Devoplus'} · {j.location} · {employmentLabel[j.employmentType]}</span>
                  </span>
                  <span className="grid h-11 w-11 shrink-0 place-items-center rounded-full bg-canvas-2 transition-all duration-300 group-open:rotate-45 group-open:bg-primary group-open:text-on-primary"><Plus className="h-5 w-5" /></span>
                </summary>
                <div className="mt-4 animate-in space-y-3 border-t border-line pt-4 text-sm leading-7">
                  <p>{j.description}</p>
                  {j.requirements && <pre className="font-sans whitespace-pre-wrap muted">{j.requirements}</pre>}
                  {j.closesAt && <p className="text-xs muted">Son başvuru: {fmt.date(j.closesAt)}</p>}
                </div>
              </details>
            ))}
            {d?.jobs.length === 0 && <p className="card p-5 muted">Şu anda açık pozisyon bulunmuyor.</p>}
          </div>
        </section>
      </main>

      <footer className="mt-24 p-3">
        <div className="card-ink mx-auto max-w-[1600px] px-6 py-10 sm:px-12">
          <div data-reveal aria-hidden className="font-display text-[17vw] leading-[0.85] font-bold tracking-tighter text-white/10 lg:text-[220px]">StajDesk</div>
          <div className="mt-8 flex flex-wrap items-center justify-between gap-4 border-t border-white/12 pt-6 text-sm muted">
            <Logo light />
            <span>© {YEAR} Devoplus · StajDesk dijital çalışma alanı</span>
            <Link to="/login" className="inline-flex items-center gap-1 font-bold text-[#ffb45b]">Portala Git <ArrowUpRight className="h-4 w-4" /></Link>
          </div>
        </div>
      </footer>
    </div>
  )
}
