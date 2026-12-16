import { Keyboard, Laptop, Monitor, PcCase, Printer, Router, ScanBarcode, Server, Smartphone, type LucideProps } from 'lucide-react'
import type { ComponentType } from 'react'
import type { AssetType } from '@/lib/types'

const byType: Record<AssetType, ComponentType<LucideProps>> = {
  Computer: PcCase, Laptop, Monitor, Printer, NetworkDevice: Router, Phone: Smartphone, Server, Peripheral: Keyboard, HandheldTerminal: ScanBarcode,
}

/** Varlık türünün görsel karşılığı */
export function AssetIcon({ type, ...props }: { type: AssetType } & LucideProps) {
  const Icon = byType[type] ?? PcCase
  return <Icon aria-hidden {...props} />
}
