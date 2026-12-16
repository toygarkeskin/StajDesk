import { useEffect, useState } from 'react'

/** Değerin, kullanıcı yazmayı bıraktıktan sonraki hâli: arama kutularının her harfte istek göndermesini önler. */
export function useDebounced<T>(value: T, ms = 250) {
  const [settled, setSettled] = useState(value)
  useEffect(() => {
    const t = setTimeout(() => setSettled(value), ms)
    return () => clearTimeout(t)
  }, [value, ms])
  return settled
}
