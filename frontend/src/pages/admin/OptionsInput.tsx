import { useState } from 'react'

const parse = (text: string) => text.split(',').map((o) => o.trim()).filter(Boolean)
const same = (a: string[], b: string[]) => a.length === b.length && a.every((x, i) => x === b[i])

/**
 * Virgülle ayrılmış seçenek listesi. Kutudaki metin ayrıca tutulur: her tuşta ayrıştırılıp geri yazılsaydı
 * virgül ve boşluk anında silinir, birden fazla ya da çok sözcüklü seçenek girilemezdi.
 */
export function OptionsInput({ options, onChange }: { options: string[]; onChange: (options: string[]) => void }) {
  const [text, setText] = useState(options.join(', '))
  // Liste dışarıdan değiştiyse (form yüklendi, alanlar yer değiştirdi) metin yenilenir.
  if (!same(parse(text), options)) setText(options.join(', '))
  return (
    <input className="input mt-2 h-8" placeholder="Seçenekler (virgülle ayırın)" aria-label="Seçenekler" value={text}
      onChange={(e) => { setText(e.target.value); onChange(parse(e.target.value)) }} />
  )
}
