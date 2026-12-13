import { fireEvent, render, screen } from '@testing-library/react'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { Modal } from './ui'

function Host() {
  const [open, setOpen] = useState(false)
  return (
    <>
      <button onClick={() => setOpen(true)}>aç</button>
      <Modal open={open} onClose={() => setOpen(false)} title="Başlık" footer={<button>Tamam</button>}>içerik</Modal>
    </>
  )
}

describe('Modal klavye odağı', () => {
  it('pencereye taşınır, Tab içeride döner, kapanınca açan düğmeye döner', () => {
    render(<Host />)
    const opener = screen.getByText('aç')
    opener.focus()
    fireEvent.click(opener)
    const dialog = screen.getByRole('dialog', { name: 'Başlık' })
    expect(dialog.contains(document.activeElement)).toBe(true)

    screen.getByText('Tamam').focus()
    fireEvent.keyDown(document.activeElement!, { key: 'Tab' })
    expect(document.activeElement).toBe(screen.getByLabelText('Kapat'))

    fireEvent.click(screen.getByLabelText('Kapat'))
    expect(document.activeElement).toBe(opener)
  })
})
