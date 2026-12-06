import { Children, cloneElement, isValidElement, useLayoutEffect, useRef, useState, type ReactElement, type ReactNode } from 'react'
import { columnsFor, fillLastRow } from '@/lib/gridFill'

/** Izgarada `span` sütun kaplayan, `Card` olmayan hücreler için sarmalayıcı (BalancedGrid span'ı kendisi verir). */
export function Cell({ span = 1, children }: { span?: number; children: ReactNode }) {
  return <div className="min-w-0 [&>*]:h-full" style={{ gridColumn: `span ${span} / span ${span}` }}>{children}</div>
}

/**
 * Kartları kapsayıcı genişliğine göre sütunlara dizer: sütun sayısı genişlikten hesaplanır, geniş kartlar `span` sütun
 * kaplar, yoğun akış ara boşlukları doldurur, satırdaki kartlar eşit yükseklikte olur ve son satırdaki boş sütunlar
 * soldaki kartlara eklenir (bkz. lib/gridFill). Sonuç: kenardan kenara dolu, ölü alan bırakmayan ızgara.
 * Çocuklar `span` prop'u alan `Card` ya da `Cell` olmalı; `false`/`null` çocuklar yok sayılır.
 */
export function BalancedGrid({ children, minCol = 320 }: { children: ReactNode; minCol?: number }) {
  const ref = useRef<HTMLDivElement>(null)
  // İlk çizim için tahmin (menü + kenar boşlukları düşülmüş); ResizeObserver gerçek genişlikle düzeltir
  const [cols, setCols] = useState(() => columnsFor((typeof window === 'undefined' ? 1280 : window.innerWidth) - 320, minCol))
  useLayoutEffect(() => {
    const el = ref.current
    if (!el) return
    const ro = new ResizeObserver(() => setCols(columnsFor(el.clientWidth, minCol)))
    ro.observe(el)
    return () => ro.disconnect()
  }, [minCol])

  const cells = Children.toArray(children).filter(isValidElement) as ReactElement<{ span?: number }>[]
  const spans = fillLastRow(cells.map((c) => c.props.span ?? 1), cols)
  return (
    <div ref={ref} data-testid="balanced-grid" className="grid items-stretch gap-4 [grid-auto-flow:dense]" style={{ gridTemplateColumns: `repeat(${cols}, minmax(0, 1fr))` }}>
      {cells.map((c, i) => cloneElement(c, { span: Math.min(spans[i], cols) }))}
    </div>
  )
}
