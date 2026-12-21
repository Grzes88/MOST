import { describe, expect, it } from 'vitest'
import { foldText, matchesQuery, searchStem, searchWords } from '../../../shared/text/search'

// The search rule shared by the panel (ingredient picker) and the blog (recipe search, web/blog/app/utils/search.ts).
describe('shared text search', () => {
  it('folds Polish letters, case and spaces', () => {
    expect(foldText('  Żurek   ŁÓDZKI ąćęńśźż ')).toBe('zurek lodzki acenszz')
  })

  it('splits folded text into words', () => {
    expect(searchWords('Żurek, 2 jajka!')).toEqual(['zurek', '2', 'jajka'])
    expect(searchWords('   ')).toEqual([])
  })

  it('stems by one letter from four letters, by two from six', () => {
    expect(searchStem('majeranek')).toBe('majeran')
    expect(searchStem('zupa')).toBe('zup')
    expect(searchStem('jaj')).toBe('jaj')
  })

  it('matches without diacritics and across Polish endings', () => {
    expect(matchesQuery('ser żółty', 'ser zolty')).toBe(true)
    expect(matchesQuery('majeranku', 'majeranek')).toBe(true)
    expect(matchesQuery('zupy', 'zupa')).toBe(true)
    expect(matchesQuery('Łosoś wędzony', 'losos')).toBe(true)
  })

  it('needs every query word and matches the beginning of a word', () => {
    expect(matchesQuery('biała kiełbasa', 'kielbasa biala')).toBe(true)
    expect(matchesQuery('biała kiełbasa', 'kielbasa wedzona')).toBe(false)
    expect(matchesQuery('kiełbasa', 'basa')).toBe(false)
  })

  it('matches everything for a query without words', () => {
    expect(matchesQuery('pieprz', '')).toBe(true)
    expect(matchesQuery('pieprz', ' , ')).toBe(true)
  })
})
