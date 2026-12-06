import { useEffect, useRef } from 'react'

/**
 * Kaydedilmemiş değişiklik kaydı. Sayfayı yeniden yükleyecek bir işlem (ör. sürüm güncellemesi) önce bunu sorar;
 * böylece kullanıcının yazdığı bir form ya da mesaj sessizce kaybolmaz.
 * Formlar `useUnsavedChanges(dirty)` ile kendini kaydeder; bileşen kapanınca kayıt otomatik silinir.
 */
const dirty = new Set<symbol>()

export const hasUnsavedChanges = () => dirty.size > 0

export function useUnsavedChanges(isDirty: boolean) {
  const id = useRef(Symbol('unsaved'))
  useEffect(() => {
    const key = id.current
    if (isDirty) dirty.add(key)
    else dirty.delete(key)
    return () => { dirty.delete(key) }
  }, [isDirty])
}

/** Yalnızca testler için. */
export const _resetUnsaved = () => dirty.clear()
