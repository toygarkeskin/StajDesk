/// <reference types="node" />
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import pkg from '../../package.json'
import data from '../releases/releases.json'
import { APP_VERSION, compareVersions, parseVersion } from './version'

/**
 * Sürüm bilgisinin tek doğruluk kaynağı bütünlüğü: package.json sürümü, sürüm geçmişi (releases.json),
 * CHANGELOG ve çalışan uygulamanın sürümü birbiriyle tutarlı olmalı; aynı sürüm numarası iki kez kullanılamaz.
 */
const releases = data.releases
// Testler frontend/ klasöründen çalışır (npm test); CHANGELOG.md deponun kökündedir
const changelog = readFileSync(resolve(process.cwd(), '..', 'CHANGELOG.md'), 'utf8')

describe('sürüm kayıtları', () => {
  it('uygulama sürümü package.json ile aynıdır ve geçerli SemVer\'dir', () => {
    expect(APP_VERSION).toBe(pkg.version)
    expect(parseVersion(APP_VERSION)).not.toBeNull()
  })

  it('en yeni kayıt uygulama sürümüdür (sürüm artırılınca not da eklenmek zorunda)', () => {
    expect(releases[0].version).toBe(pkg.version)
  })

  it('kayıtlar en yeniden eskiye sıralı ve sürüm numaraları benzersizdir', () => {
    const versions = releases.map((r) => r.version)
    expect(new Set(versions).size).toBe(versions.length)
    for (let i = 1; i < versions.length; i++) expect(compareVersions(versions[i - 1], versions[i]), `${versions[i - 1]} > ${versions[i]}`).toBeGreaterThan(0)
  })

  it('her kaydın tarihi geçerli, tarihler sürümle birlikte azalıyor ve en az bir not var', () => {
    for (const r of releases) {
      expect(r.date, r.version).toMatch(/^\d{4}-\d{2}-\d{2}$/)
      expect(Number.isNaN(Date.parse(r.date)), r.version).toBe(false)
      expect(r.features.length + r.improvements.length + r.fixes.length, `${r.version} notu boş`).toBeGreaterThan(0)
      for (const t of [...r.features, ...r.improvements, ...r.fixes]) expect(t.trim().length, `${r.version}: boş madde`).toBeGreaterThan(10)
    }
    for (let i = 1; i < releases.length; i++) expect(releases[i - 1].date >= releases[i].date, 'yeni sürümün tarihi eskisinden önce olamaz').toBe(true)
  })

  it('her sürümün CHANGELOG.md\'de karşılığı vardır', () => {
    const headings = changelog.split(/\r?\n/).filter((l) => l.startsWith('## ['))
    for (const r of releases) expect(headings.some((h) => h.startsWith(`## [${r.version}]`)), `CHANGELOG'da "## [${r.version}]" başlığı yok`).toBe(true)
  })
})
