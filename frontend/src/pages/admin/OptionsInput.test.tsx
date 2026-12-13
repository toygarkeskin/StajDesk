import { fireEvent, render, screen } from '@testing-library/react'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { OptionsInput } from './OptionsInput'

function Host({ initial }: { initial: string[] }) {
  const [options, setOptions] = useState(initial)
  return (
    <>
      <OptionsInput options={options} onChange={setOptions} />
      <output>{JSON.stringify(options)}</output>
      <button onClick={() => setOptions(['x', 'y'])}>değiştir</button>
    </>
  )
}

describe('OptionsInput', () => {
  const input = () => screen.getByLabelText<HTMLInputElement>('Seçenekler')
  const type = (value: string) => fireEvent.change(input(), { target: { value } })

  it('yazarken virgülü ve boşluğu korur', () => {
    render(<Host initial={[]} />)
    for (const v of ['Dizüstü', 'Dizüstü ', 'Dizüstü Bilgisayar', 'Dizüstü Bilgisayar,', 'Dizüstü Bilgisayar, ']) {
      type(v)
      expect(input().value).toBe(v)
    }
    type('Dizüstü Bilgisayar, Monitör')
    expect(screen.getByRole('status').textContent).toBe('["Dizüstü Bilgisayar","Monitör"]')
  })

  it('liste dışarıdan değişince metni yeniler', () => {
    render(<Host initial={['a']} />)
    fireEvent.click(screen.getByText('değiştir'))
    expect(input().value).toBe('x, y')
  })
})
