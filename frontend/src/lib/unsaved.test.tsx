import { renderHook } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { _resetUnsaved, hasUnsavedChanges, useUnsavedChanges } from './unsaved'

afterEach(_resetUnsaved)

describe('useUnsavedChanges', () => {
  it('değişiklik varken kayıtlıdır, temizlenince silinir', () => {
    const { rerender } = renderHook(({ d }) => useUnsavedChanges(d), { initialProps: { d: false } })
    expect(hasUnsavedChanges()).toBe(false)
    rerender({ d: true })
    expect(hasUnsavedChanges()).toBe(true)
    rerender({ d: false })
    expect(hasUnsavedChanges()).toBe(false)
  })

  it('bileşen kapanınca kayıt kendiliğinden silinir', () => {
    const { unmount } = renderHook(() => useUnsavedChanges(true))
    expect(hasUnsavedChanges()).toBe(true)
    unmount()
    expect(hasUnsavedChanges()).toBe(false)
  })

  it('birden fazla form birbirini silmez', () => {
    const a = renderHook(() => useUnsavedChanges(true))
    const b = renderHook(() => useUnsavedChanges(true))
    a.unmount()
    expect(hasUnsavedChanges()).toBe(true)
    b.unmount()
    expect(hasUnsavedChanges()).toBe(false)
  })
})
