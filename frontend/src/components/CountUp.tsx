import { useLayoutEffect, useRef } from 'react'
import { fmt } from '@/lib/format'
import { prefersReducedMotion } from '@/lib/motion'

/**
 * Sayı her görünür olduğunda sıfırdan hedefe sayar. Metni doğrudan yazar: sayarken React yeniden çizilmez.
 * Ekran okuyucu ve azaltılmış hareket için sonuç her zaman gerçek değerdir.
 */
export function CountUp({ value, digits = 0 }: { value: number; digits?: number }) {
  const ref = useRef<HTMLSpanElement>(null)
  useLayoutEffect(() => {
    const el = ref.current
    if (!el) return
    el.textContent = fmt.number(value, digits)
    if (typeof IntersectionObserver === 'undefined' || prefersReducedMotion() || !value) return
    let frame = 0
    const io = new IntersectionObserver(([e]) => {
      cancelAnimationFrame(frame)
      if (!e.isIntersecting) return
      const start = performance.now()
      const step = (now: number) => {
        const p = Math.min(1, Math.max(0, (now - start) / 700))
        const text = fmt.number(p === 1 ? value : value * (1 - Math.pow(1 - p, 3)), digits)
        if (el.textContent !== text) el.textContent = text
        if (p < 1) frame = requestAnimationFrame(step)
      }
      frame = requestAnimationFrame(step)
    })
    io.observe(el)
    return () => { io.disconnect(); cancelAnimationFrame(frame) }
  }, [value, digits])
  return <span ref={ref} className="tabular-nums" aria-label={fmt.number(value, digits)}>{fmt.number(value, digits)}</span>
}
