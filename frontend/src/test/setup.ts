import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach } from 'vitest'

// Varsayılan 1 sn, işlemci yoğunken (e2e / CI) `findBy*` sorgularını gereksiz düşürüyordu.
configure({ asyncUtilTimeout: 5000 })

afterEach(() => cleanup())

// jsdom'da ResizeObserver yoktur. Testler kendi taklidini koyup `vi.unstubAllGlobals()` ile kaldırınca, bileşenin geç kalan bir efekti
// (ör. UpdateBanner) `new ResizeObserver` çağırıp "ResizeObserver is not defined" ile testi aralıklı kırıyordu. Varsayılan boş uygulama bunu önler;
// kendi taklidini koyan testler `vi.stubGlobal` ile bunu geçici olarak ezmeye devam eder.
if (!('ResizeObserver' in globalThis)) {
  globalThis.ResizeObserver = class {
    observe() {}
    unobserve() {}
    disconnect() {}
  } as unknown as typeof ResizeObserver
}
