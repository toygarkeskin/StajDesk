import { useEffect, useRef } from 'react'

/**
 * Açık katman yığını: iç içe modal/çekmecede Escape yalnızca en üsttekini kapatır ve gövde kaydırma kilidi
 * son katman kapanana kadar korunur (sıra karışsa bile kilit takılı kalmaz).
 * Modal, çekmece ve mobil menü çekmecesi aynı yığını paylaşır.
 */
const layerStack: symbol[] = []

export function useEscape(onClose: () => void, open: boolean) {
  const closeRef = useRef(onClose)
  useEffect(() => { closeRef.current = onClose }, [onClose])
  useEffect(() => {
    if (!open) return
    const id = Symbol('layer')
    layerStack.push(id)
    document.body.style.overflow = 'hidden'
    const h = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || layerStack[layerStack.length - 1] !== id) return
      e.stopPropagation()
      closeRef.current()
    }
    window.addEventListener('keydown', h)
    return () => {
      window.removeEventListener('keydown', h)
      layerStack.splice(layerStack.indexOf(id), 1)
      if (layerStack.length === 0) document.body.style.overflow = ''
    }
  }, [open])
}
