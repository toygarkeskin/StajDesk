import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import { api, ApiError } from '@/lib/api'
import Notifications from './Notifications'

vi.mock('@/lib/realtime', () => ({ usePollInterval: () => false }))
afterEach(() => vi.restoreAllMocks())

it('"okundu" yazılamasa da (salt okunur demo) bildirimin sayfası açılır', async () => {
  vi.spyOn(api, 'get').mockResolvedValue([{ id: 1, title: 'Talep atandı', body: '', link: '/hedef', isRead: false, createdAt: '2027-01-01T10:00:00Z' }])
  const post = vi.spyOn(api, 'post').mockRejectedValue(new ApiError('Demo', 403, 'DEMO_READ_ONLY'))
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter><Routes><Route path="/" element={<Notifications />} /><Route path="/hedef" element={<p>hedef sayfa</p>} /></Routes></MemoryRouter>
    </QueryClientProvider>,
  )
  fireEvent.click(await screen.findByText('Talep atandı'))
  expect(await screen.findByText('hedef sayfa')).toBeInTheDocument()
  expect(post).toHaveBeenCalledWith('/notifications/1/read')
})
