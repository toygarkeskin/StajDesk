/** Aynı tarayıcıdaki sekmeler arasında tek seferde bir işlem: `name` kilidi alınmadan `fn` başlamaz. İç içe çağrılamaz. */
export function withTabLock<T>(name: string, fn: () => Promise<T>): Promise<T> {
  if (typeof navigator === 'undefined' || !navigator.locks) return fn()
  return navigator.locks.request(name, fn) as Promise<T>
}
