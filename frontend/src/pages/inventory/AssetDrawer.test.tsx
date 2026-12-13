import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen } from '@testing-library/react'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { AssetDrawer } from './Inventory'

vi.mock('@/lib/queries', () => ({ useDepartments: () => ({ data: [] }) }))

function Host() {
  const [open, setOpen] = useState(true)
  return (
    <QueryClientProvider client={new QueryClient()}>
      <button onClick={() => setOpen(true)}>aç</button>
      <AssetDrawer open={open} onClose={() => setOpen(false)} />
    </QueryClientProvider>
  )
}

describe('AssetDrawer', () => {
  const name = () => document.querySelector<HTMLInputElement>('input[name="name"]')!

  it('kapatılıp yeniden açılınca önceki girişi göstermez', () => {
    render(<Host />)
    fireEvent.change(name(), { target: { value: 'Yarım kalan kayıt' } })
    fireEvent.click(screen.getByText('Vazgeç'))
    fireEvent.click(screen.getByText('aç'))
    expect(name().value).toBe('')
  })
})
