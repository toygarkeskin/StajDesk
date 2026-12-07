import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { Field } from './ui'

describe('Field: etiket ve açıklama bağlantısı', () => {
  it('yerel girdiye etiketi bağlar; etikete tıklamak alana odaklar', async () => {
    render(<Field label="Ad" required><input /></Field>)
    const input = screen.getByLabelText(/Ad/)
    expect(input.tagName).toBe('INPUT')
    expect(input).toHaveAttribute('aria-required', 'true')
    await userEvent.click(screen.getByText('Ad'))
    expect(input).toHaveFocus()
  })

  it('select ve textarea için de çalışır', () => {
    render(<><Field label="Departman"><select><option>A</option></select></Field><Field label="Gerekçe"><textarea /></Field></>)
    expect(screen.getByLabelText('Departman').tagName).toBe('SELECT')
    expect(screen.getByLabelText('Gerekçe').tagName).toBe('TEXTAREA')
  })

  it('hata metnini açıklama olarak bağlar ve alanı geçersiz işaretler', () => {
    render(<Field label="E-posta" error="Geçerli bir e-posta giriniz."><input /></Field>)
    const input = screen.getByLabelText('E-posta')
    expect(input).toHaveAttribute('aria-invalid', 'true')
    expect(input).toHaveAccessibleDescription('Geçerli bir e-posta giriniz.')
  })

  it('yardım metnini açıklama olarak bağlar', () => {
    render(<Field label="Unvan" help="Sistem rolünden bağımsızdır."><input /></Field>)
    expect(screen.getByLabelText('Unvan')).toHaveAccessibleDescription('Sistem rolünden bağımsızdır.')
  })

  it('verilen id ve htmlFor korunur', () => {
    render(<><Field label="Bir"><input id="ozel" /></Field><Field label="İki" htmlFor="dis"><div><input id="dis" /></div></Field></>)
    expect(screen.getByLabelText('Bir')).toHaveAttribute('id', 'ozel')
    expect(screen.getByLabelText('İki')).toHaveAttribute('id', 'dis')
  })

  it('bileşen sarıldığında ona dokunmaz', () => {
    const Custom = () => <span data-testid="c">özel</span>
    render(<Field label="Kişi"><Custom /></Field>)
    expect(screen.getByTestId('c')).not.toHaveAttribute('id')
  })
})
