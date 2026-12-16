import { FileText, type LucideProps } from 'lucide-react'
import { icons } from './iconMap'

/** Backend'den gelen ikon adını (ör. "CalendarDays") lucide bileşenine çevirir; bilinmeyen ad belge ikonu olur. */
export function DynamicIcon({ name, ...props }: { name: string } & LucideProps) {
  const Cmp = icons[name] ?? FileText
  return <Cmp {...props} />
}
