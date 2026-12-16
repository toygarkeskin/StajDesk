import { useEffect, useLayoutEffect, useRef } from 'react'

export const prefersReducedMotion = () => typeof window !== 'undefined' && !!window.matchMedia?.('(prefers-reduced-motion: reduce)').matches

/**
 * `[data-reveal]` öğelerini izler. Görünüm alanından tamamen çıkan öğe gizlenir, geri girince yeniden açılır (iki yönde).
 * Giriş ve çıkış eşikleri ayrıdır: öğe tam sınırda dururken yanıp sönmez. Azaltılmış hareket istenirse hiçbir şey yapmaz.
 */
export function useScrollReveal() {
  useEffect(() => {
    if (typeof IntersectionObserver === 'undefined' || prefersReducedMotion()) return
    const enter = new IntersectionObserver((entries) => {
      for (const e of entries) if (e.isIntersecting) (e.target as HTMLElement).dataset.shown = 'true'
    }, { rootMargin: '0px 0px -5% 0px' })
    const leave = new IntersectionObserver((entries) => {
      for (const e of entries) {
        if (e.isIntersecting) continue
        const el = e.target as HTMLElement
        // Yukarıdan çıkan öğe geri gelirken yukarıdan, alttan çıkan alttan açılır
        el.style.setProperty('--from', e.boundingClientRect.top < 0 ? '-26px' : '26px')
        el.dataset.shown = 'false'
      }
    }, { rootMargin: '48px 0px' })
    const watch = (root: ParentNode) => {
      const found = [...root.querySelectorAll<HTMLElement>('[data-reveal]')]
      if (root instanceof HTMLElement && root.hasAttribute('data-reveal')) found.push(root)
      for (const el of found) { enter.observe(el); leave.observe(el) }
    }
    watch(document.body)
    const mo = new MutationObserver((list) => {
      for (const m of list) m.addedNodes.forEach((n) => { if (n instanceof HTMLElement) watch(n) })
    })
    mo.observe(document.body, { childList: true, subtree: true })
    return () => { mo.disconnect(); enter.disconnect(); leave.disconnect() }
  }, [])
}

/**
 * Pencere ve çekmecelerin kapanış hareketi. Bileşen hemen kaldırılır (durum ve odak mantığı değişmez);
 * ekranda 180 ms kalan şey, tıklanamayan ve erişilebilirlik ağacında yer almayan bir kopyadır.
 */
export function useExitGhost(to: string) {
  const ref = useRef<HTMLDivElement>(null)
  useLayoutEffect(() => {
    const el = ref.current
    return () => {
      if (!el || typeof el.animate !== 'function' || prefersReducedMotion()) return
      const ghost = el.cloneNode(true) as HTMLElement
      for (const n of [ghost, ...ghost.querySelectorAll('*')]) for (const a of ['id', 'role', 'aria-modal', 'aria-label', 'aria-labelledby', 'data-testid']) n.removeAttribute(a)
      ghost.setAttribute('aria-hidden', 'true')
      ghost.inert = true
      ghost.style.pointerEvents = 'none'
      const scrolled = [...el.querySelectorAll('*')].map((n, i) => [i, n.scrollTop] as const).filter(([, top]) => top > 0)
      document.body.append(ghost)
      const copies = ghost.querySelectorAll('*')
      for (const [i, top] of scrolled) copies[i].scrollTop = top
      const t = { duration: 180, easing: 'ease-in', fill: 'forwards' } as const
      const panel = ghost.lastElementChild as HTMLElement
      panel.style.animation = 'none'
      panel.animate({ opacity: 0, transform: to }, t)
      ghost.animate({ opacity: 0 }, t).finished.finally(() => ghost.remove())
    }
  }, [to])
  return ref
}

/** Seçim işareti (hap) eski sekmeden yenisine kayar. İşaret seçili düğmenin içinde durur; ölçüm yalnızca seçim değişince yapılır. */
export function useSlidingPill(value: string) {
  const ref = useRef<HTMLSpanElement>(null)
  const last = useRef<{ left: number; width: number } | null>(null)
  useLayoutEffect(() => {
    const el = ref.current
    const button = el?.parentElement
    if (!el || !button) { last.current = null; return }
    const now = { left: button.offsetLeft, width: button.offsetWidth }
    const from = last.current
    last.current = now
    if (!from || from.left === now.left || typeof el.animate !== 'function' || prefersReducedMotion()) return
    el.animate([{ left: `${from.left - now.left}px`, width: `${from.width}px` }, { left: '0px', width: `${now.width}px` }], { duration: 320, easing: 'cubic-bezier(0.2, 0.8, 0.2, 1)' })
  }, [value])
  return ref
}
