import { describe, expect, it } from 'vitest'
import catalog from '../../../backend/src/StajDesk.Infrastructure/Seed/FormCatalog.cs?raw'
import builder from '../pages/admin/FormBuilder.tsx?raw'
import { icons } from './iconMap'

describe('DynamicIcon', () => {
  it('form kataloğundaki ve tasarımcıdaki her ikonu tanır', () => {
    const used = [
      ...[...catalog.matchAll(/"([A-Z][a-zA-Z0-9]+)", *"#[0-9a-fA-F]{6}"/g)].map((m) => m[1]),
      ...[...builder.match(/const icons = \[([^\]]+)\]/)![1].matchAll(/'([A-Za-z0-9]+)'/g)].map((m) => m[1]),
    ]
    expect(used.length).toBeGreaterThan(40)
    expect(used.filter((n) => !(n in icons))).toEqual([])
  })
})
