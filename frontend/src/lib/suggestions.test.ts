import { expect, it } from 'vitest'
import { byFrequency } from './suggestions'

it('boşları atar, en sık geçeni başa alır', () => {
  expect(byFrequency(['Ankara', ' ', 'İstanbul', null, 'İstanbul ', undefined])).toEqual(['İstanbul', 'Ankara'])
})
