import {
  ArrowLeftRight, BadgeCheck, Banknote, BarChart3, CalendarDays, Car, ClipboardCheck, ClipboardList,
  Clock, Database, FileCheck, FileSearch, FileSpreadsheet, FileText, Gift, Globe,
  GraduationCap, IdCard, KeyRound, Lightbulb, Megaphone, Monitor, Package, Plane,
  Receipt, Rocket, Scale, ScanBarcode, ScanLine, ScrollText, ShieldCheck, Shirt,
  Store, Tags, TriangleAlert, Truck, UserMinus, UserPlus, Users, Wallet,
  Workflow, Wrench,
  type LucideProps,
} from 'lucide-react'

import type { ComponentType } from 'react'

// Tüm lucide paketini içeri almak paketi ~700 KB büyütüyordu: yalnızca form kataloğu ve form tasarımcısının sunduğu ikonlar alınır.
// Yeni bir ikon eklenirse buraya da yazılmalı (icon.test.tsx kataloğu denetler).
export const icons: Record<string, ComponentType<LucideProps>> = {
  ArrowLeftRight, BadgeCheck, Banknote, BarChart3, CalendarDays, Car, ClipboardCheck, ClipboardList,
  Clock, Database, FileCheck, FileSearch, FileSpreadsheet, FileText, Gift, Globe,
  GraduationCap, IdCard, KeyRound, Lightbulb, Megaphone, Monitor, Package, Plane,
  Receipt, Rocket, Scale, ScanBarcode, ScanLine, ScrollText, ShieldCheck, Shirt,
  Store, Tags, TriangleAlert, Truck, UserMinus, UserPlus, Users, Wallet,
  Workflow, Wrench,
}

