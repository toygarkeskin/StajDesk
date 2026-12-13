import { useEffect, useRef } from 'react'

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'

/**
 * Modal ve çekmecede klavye odağı: açılınca pencereye taşınır, Tab pencere içinde döner, kapanınca açan öğeye geri verilir.
 * Dinleyici panelin kendisinde olduğu için iç içe pencerelerde yalnızca odaktaki (en üstteki) çalışır.
 */
export function useDialogFocus<T extends HTMLElement>(open: boolean) {
  const ref = useRef<T>(null)
  useEffect(() => {
    const panel = ref.current
    if (!open || !panel) return
    const previous = document.activeElement as HTMLElement | null
    if (!panel.contains(document.activeElement)) panel.focus()
    const trap = (e: KeyboardEvent) => {
      if (e.key !== 'Tab') return
      const items = [...panel.querySelectorAll<HTMLElement>(FOCUSABLE)]
      if (items.length === 0) return e.preventDefault()
      const first = items[0]
      const last = items[items.length - 1]
      const active = document.activeElement
      if (e.shiftKey && (active === first || active === panel)) { e.preventDefault(); last.focus() }
      else if (!e.shiftKey && active === last) { e.preventDefault(); first.focus() }
    }
    panel.addEventListener('keydown', trap)
    return () => {
      panel.removeEventListener('keydown', trap)
      if (previous?.isConnected) previous.focus()
    }
  }, [open])
  return ref
}
