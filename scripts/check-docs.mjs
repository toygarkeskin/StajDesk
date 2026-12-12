#!/usr/bin/env node
// Markdown belgelerindeki göreli bağlantıları denetler: hedef dosya var mı, "#başlık" çapası o dosyada bulunuyor mu.
//   node scripts/check-docs.mjs
// Dış bağlantılar (http, mailto) denetlenmez: ağa bağlı olmayan, her çalıştırmada aynı sonucu veren bir denetimdir.
import { execFileSync } from 'node:child_process'
import { existsSync, readFileSync, statSync } from 'node:fs'
import { dirname, join, relative, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const files = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard', '*.md'], { cwd: root, encoding: 'utf8' })
  .split('\0')
  .filter(Boolean)

const withoutCode = (text) => text.replace(/^(```|~~~)[\s\S]*?^\1/gm, '').replace(/`[^`\n]*`/g, '')

/** GitHub'ın başlıktan çapa üretme kuralı. */
const slug = (heading) =>
  heading
    .replace(/\[([^\]]*)\]\([^)]*\)/g, '$1')
    .trim()
    .toLowerCase()
    .replace(/[^\p{L}\p{N}\p{M} _-]/gu, '')
    .replace(/ /g, '-')

const anchorCache = new Map()
function anchorsOf(path) {
  if (!anchorCache.has(path)) {
    const text = readFileSync(path, 'utf8').replace(/^(```|~~~)[\s\S]*?^\1/gm, '')
    const seen = new Map()
    const anchors = new Set()
    for (const [, heading] of text.matchAll(/^#{1,6}\s+(.+?)\s*#*\s*$/gm)) {
      const base = slug(heading.replace(/`/g, ''))
      const n = seen.get(base) ?? 0
      seen.set(base, n + 1)
      anchors.add(n ? `${base}-${n}` : base)
    }
    for (const [, id] of text.matchAll(/<a\s+(?:id|name)="([^"]+)"/g)) anchors.add(id)
    anchorCache.set(path, anchors)
  }
  return anchorCache.get(path)
}

const problems = []
let checked = 0
for (const file of files) {
  const text = withoutCode(readFileSync(join(root, file), 'utf8'))
  const links = [...text.matchAll(/\]\(\s*<?([^)\s>]+)>?(?:\s+"[^"]*")?\s*\)/g), ...text.matchAll(/(?:src|href)="([^"]+)"/g)]
  for (const [, link] of links) {
    if (/^[a-z][a-z0-9+.-]*:/i.test(link) || link.startsWith('//')) continue
    const [path, anchor] = link.split('#')
    const target = path ? resolve(root, dirname(file), decodeURIComponent(path)) : join(root, file)
    checked++
    if (relative(root, target).startsWith('..')) continue // depo dışı GitHub yolları (../../security gibi)
    if (!existsSync(target)) problems.push(`${file}: hedef yok → ${link}`)
    else if (anchor && target.endsWith('.md') && statSync(target).isFile() && !anchorsOf(target).has(decodeURIComponent(anchor).toLowerCase()))
      problems.push(`${file}: başlık yok → ${link}`)
  }
}

if (problems.length) {
  console.error(problems.join('\n'))
  console.error(`\n${problems.length} kırık bağlantı (${files.length} belge, ${checked} bağlantı denetlendi).`)
  process.exit(1)
}
console.log(`${files.length} belge, ${checked} bağlantı: tümü geçerli.`)
