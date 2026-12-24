// @vitest-environment jsdom

import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { searchCandidates, type CandidatePage } from './api'

vi.mock('./api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./api')>()
  return { ...actual, searchCandidates: vi.fn() }
})

const mockedSearchCandidates = vi.mocked(searchCandidates)

beforeEach(() => {
  localStorage.clear()
  localStorage.setItem('candidate-search-token', 'test-token')
  mockedSearchCandidates.mockReset()
  mockedSearchCandidates.mockImplementation(async (_token, _filters, page, pageSize) =>
    createPage(page, pageSize))
})

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.clearAllMocks()
})

describe('candidate search screen', () => {
  it('shows age sort labels that match the selected sort field', async () => {
    render(<App />)
    await screen.findByText('25 matching profiles')

    fireEvent.change(screen.getByLabelText('Sort by'), { target: { value: 'age' } })

    expect(screen.getByRole('option', { name: 'Age: High to Low' })).toBeTruthy()
    expect(screen.getByRole('option', { name: 'Age: Low to High' })).toBeTruthy()
    await waitFor(() => {
      expect(mockedSearchCandidates).toHaveBeenLastCalledWith(
        'test-token',
        expect.objectContaining({ sortBy: 'age' }),
        1,
        20,
        expect.any(Function),
      )
    })
  })

  it('navigates between pages and disables previous/next at the boundaries', async () => {
    render(<App />)
    await screen.findAllByText('Page 1 of 2')

    const previous = screen.getByRole('button', { name: 'Previous' })
    const next = screen.getByRole('button', { name: 'Next' })
    expect(previous.hasAttribute('disabled')).toBe(true)
    expect(next.hasAttribute('disabled')).toBe(false)

    fireEvent.click(next)
    await screen.findAllByText('Page 2 of 2')
    expect(screen.getByRole('button', { name: 'Previous' }).hasAttribute('disabled')).toBe(false)
    expect(screen.getByRole('button', { name: 'Next' }).hasAttribute('disabled')).toBe(true)

    fireEvent.click(screen.getByRole('button', { name: 'Previous' }))
    await screen.findAllByText('Page 1 of 2')
    expect(screen.getByRole('button', { name: 'Previous' }).hasAttribute('disabled')).toBe(true)
  })
})

function createPage(page: number, pageSize: number): CandidatePage {
  return {
    page,
    pageSize,
    totalCount: 25,
    items: [{
      id: `candidate-${page}`,
      name: `Candidate ${page}`,
      age: 30,
      gender: 'Female',
      education: 'MBA',
      location: 'Kochi',
      createdAt: '2026-09-15',
      lastLoginAt: '2026-09-16',
    }],
  }
}
