import clsx, { type ClassValue } from 'clsx'

export const cn = (...v: ClassValue[]) => clsx(v)

/** Rengi saydamlık ile yumuşatır (#rrggbb → rgba) */
export const tint = (hex: string, alpha: number) => {
  const h = hex.replace('#', '')
  const n = parseInt(h.length === 3 ? h.split('').map((c) => c + c).join('') : h, 16)
  return `rgba(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255}, ${alpha})`
}

/** Kişi adından tutarlı avatar rengi */
export const avatarColor = (seed: string) => {
  const palette = ['#5b5ce2', '#7c4fd0', '#2563a8', '#0d7f99', '#0f7a63', '#a86410', '#a8477f', '#3f46a8', '#3d5a80', '#8a5a2b']
  let h = 0
  for (const c of seed) h = (h * 31 + c.charCodeAt(0)) >>> 0
  return palette[h % palette.length]
}

export const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms))
