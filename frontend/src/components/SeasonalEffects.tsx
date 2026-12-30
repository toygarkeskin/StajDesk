import { useEffect, useRef } from 'react'
import { prefersReducedMotion } from '@/lib/motion'
import { useNewYear } from '@/lib/seasonal'
import { useUi } from '@/store/ui'

const FRAME_MS = 33 // saniyede ~30 kare: kar için yeterli, eski bilgisayarları yormaz

/** Tıklamayı engellemeyen, pencere ve çekmecelerin altında kalan kar. Sekme arka plandayken tarayıcı çizimi durdurur. */
function Snow() {
  const ref = useRef<HTMLCanvasElement>(null)
  const theme = useUi((s) => s.theme)
  useEffect(() => {
    const canvas = ref.current
    const ctx = canvas?.getContext('2d')
    if (!canvas || !ctx) return
    let w = 0, h = 0, raf = 0, last = 0
    let flakes: { x: number; y: number; r: number; v: number; p: number }[] = []
    const resize = () => {
      const dpr = Math.min(window.devicePixelRatio || 1, 1.5)
      w = window.innerWidth; h = window.innerHeight
      canvas.width = w * dpr; canvas.height = h * dpr
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0)
      const count = Math.round(Math.min(80, Math.max(24, (w * h) / 20_000)))
      flakes = Array.from({ length: count }, () => ({ x: Math.random() * w, y: Math.random() * h, r: 1 + Math.random() * 2.4, v: 18 + Math.random() * 34, p: Math.random() * Math.PI * 2 }))
    }
    const draw = (t: number) => {
      raf = requestAnimationFrame(draw)
      if (t - last < FRAME_MS) return
      const dt = Math.min(0.1, (t - last) / 1000) // sekmeye dönünce taneler sıçramasın
      last = t
      ctx.clearRect(0, 0, w, h)
      ctx.fillStyle = theme === 'dark' ? 'rgb(255 255 255 / 0.75)' : 'rgb(120 150 200 / 0.6)' // açık temada beyaz kar görünmez
      ctx.beginPath()
      for (const f of flakes) {
        f.y += f.v * dt
        const x = f.x + Math.sin(t / 1400 + f.p) * 14
        if (f.y > h + 4) { f.y = -4; f.x = Math.random() * w }
        ctx.moveTo(x + f.r, f.y)
        ctx.arc(x, f.y, f.r, 0, Math.PI * 2)
      }
      ctx.fill()
    }
    resize()
    window.addEventListener('resize', resize)
    raf = requestAnimationFrame(draw)
    return () => { cancelAnimationFrame(raf); window.removeEventListener('resize', resize) }
  }, [theme])
  return <canvas ref={ref} aria-hidden data-testid="snow" className="seasonal-snow" />
}

/** Yılbaşı görünümü: yönetimden açıkken kök öğeye `new-year` sınıfını koyar (stiller seasonal.css), ışıkları ve karı çizer. */
export function SeasonalEffects() {
  const on = useNewYear()
  useEffect(() => {
    document.documentElement.classList.toggle('new-year', on)
    return () => document.documentElement.classList.remove('new-year')
  }, [on])
  if (!on) return null
  return (
    <>
      <div aria-hidden data-testid="lights" className="seasonal-lights"><span /><span /></div>
      {!prefersReducedMotion() && <Snow />}
    </>
  )
}
