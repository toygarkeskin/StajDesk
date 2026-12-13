import type { KeyboardEvent } from 'react'

/** Tıklanabilir tablo satırı klavyeyle de açılır (Enter / Boşluk). Satır içindeki düğme ve bağlantılar kendi işini yapar. */
export const rowProps = (open: () => void) => ({
  tabIndex: 0,
  onClick: open,
  onKeyDown: (e: KeyboardEvent) => {
    if (e.target !== e.currentTarget || (e.key !== 'Enter' && e.key !== ' ')) return
    e.preventDefault()
    open()
  },
})
