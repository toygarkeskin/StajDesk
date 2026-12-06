import { useEffect, useState } from 'react'
import { http } from './api'

/**
 * Profil fotoğrafları kimlik doğrulamalı uçtan gelir; <img src> Bearer başlığı gönderemediği için
 * görüntü yetkili istekle blob olarak çekilir ve nesne URL'si olarak bellekte önbelleğe alınır.
 * Anahtar kullanıcı + dosya kimliğidir: fotoğraf değişince dosya kimliği değişir, eski önbellek kendiliğinden kullanılmaz.
 */
const cache = new Map<string, Promise<string | null>>()

function load(userId: string, fileId: string): Promise<string | null> {
  const key = `${userId}:${fileId}`
  let p = cache.get(key)
  if (!p) {
    p = http.get(`/users/${userId}/photo`, { responseType: 'blob' })
      .then((r) => URL.createObjectURL(r.data as Blob))
      .catch(() => { cache.delete(key); return null })
    cache.set(key, p)
  }
  return p
}

/** Fotoğrafın nesne URL'si; fotoğraf yoksa ya da yüklenemediyse null (arayüz baş harflere döner). */
export function usePhotoUrl(userId?: string | null, fileId?: string | null): string | null {
  const key = userId && fileId ? `${userId}:${fileId}` : null
  // Sonuç anahtarıyla birlikte tutulur: kullanıcı ya da fotoğraf değişince eski görüntü yanlışlıkla gösterilmez.
  const [loaded, setLoaded] = useState<{ key: string; url: string | null } | null>(null)
  useEffect(() => {
    if (!userId || !fileId || !key) return
    let alive = true
    load(userId, fileId).then((u) => { if (alive) setLoaded({ key, url: u }) })
    return () => { alive = false }
  }, [userId, fileId, key])
  return key && loaded?.key === key ? loaded.url : null
}

/** Yalnızca testler için. */
export const _resetPhotoCache = () => cache.clear()
