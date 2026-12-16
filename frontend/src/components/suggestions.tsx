import { useId, type InputHTMLAttributes, type Ref } from 'react'
import { useDepartmentTitles, useLocations } from '@/lib/suggestions'
import type { JobTitle } from '@/lib/types'

/** Unvan seçenekleri: seçili departmanda kullanılanlar başta, diğerleri altında (yeni bir unvan da verilebilsin). */
export function TitleOptions({ titles, departmentId }: { titles?: JobTitle[]; departmentId?: number }) {
  const used = useDepartmentTitles(departmentId)
  const option = (t: JobTitle) => <option key={t.id} value={t.id}>{t.name}</option>
  const mine = titles?.filter((t) => used.has(t.name)) ?? []
  if (mine.length === 0) return <>{titles?.map(option)}</>
  return (
    <>
      <optgroup label="Bu departmandaki unvanlar">{mine.map(option)}</optgroup>
      <optgroup label="Diğer unvanlar">{titles?.filter((t) => !used.has(t.name)).map(option)}</optgroup>
    </>
  )
}

/** Serbest yazılabilen, kayıtlı yerleri öneren alan */
export function SuggestInput({ options, ...props }: InputHTMLAttributes<HTMLInputElement> & { options: string[]; ref?: Ref<HTMLInputElement> }) {
  const id = useId()
  return (
    <>
      <input className="input" list={id} autoComplete="off" {...props} />
      <datalist id={id}>{options.map((o) => <option key={o} value={o} />)}</datalist>
    </>
  )
}

export function LocationInput({ departmentId, ...props }: InputHTMLAttributes<HTMLInputElement> & { departmentId?: number; ref?: Ref<HTMLInputElement> }) {
  const { options } = useLocations(departmentId)
  return <SuggestInput options={options} placeholder="Yazın ya da listeden seçin" {...props} />
}
