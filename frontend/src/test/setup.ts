import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach } from 'vitest'

// Varsayılan 1 sn, işlemci yoğunken (e2e / CI) `findBy*` sorgularını gereksiz düşürüyordu.
configure({ asyncUtilTimeout: 5000 })

afterEach(() => cleanup())
