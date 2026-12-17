import type { BookAuthor, Loan } from '~/types/library'
import { LoanStatus } from '~/types/library'

export function formatAuthors(authors: BookAuthor[], separator = ' · '): string {
  return authors.map(author => `${author.firstName} ${author.lastName}`.trim()).filter(Boolean).join(separator)
}

export function fullName(firstName: string, lastName: string): string {
  return `${firstName} ${lastName}`.trim()
}

const dateFormatter = new Intl.DateTimeFormat('zh-CN', {
  year: 'numeric',
  month: 'short',
  day: 'numeric',
})

/** Parses a DateOnly string (yyyy-MM-dd) as a local calendar date, avoiding UTC day shifts. */
export function parseDateOnly(value: string | null | undefined): Date | null {
  if (!value) return null
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value)
  if (!match) return null
  const date = new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]))
  return Number.isNaN(date.getTime()) ? null : date
}

export function formatDate(value: string | null | undefined): string {
  const date = parseDateOnly(value)
  if (!date) return '—'
  return dateFormatter.format(date)
}

export function toDateOnly(date: Date): string {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

export function addDaysToDateOnly(value: string, days: number): string {
  const date = parseDateOnly(value)
  if (!date) return value
  date.setDate(date.getDate() + days)
  return toDateOnly(date)
}

export function daysBetween(from: string, to: string): number | null {
  const start = parseDateOnly(from)
  const end = parseDateOnly(to)
  if (!start || !end) return null
  return Math.round((end.getTime() - start.getTime()) / 86_400_000)
}

export interface LoanStatusDisplay {
  label: string
  tone: 'active' | 'overdue' | 'returned'
}

export function loanStatusDisplay(status: number): LoanStatusDisplay {
  if (status === LoanStatus.Returned) return { label: '已归还', tone: 'returned' }
  if (status === LoanStatus.Overdue) return { label: '已逾期', tone: 'overdue' }
  return { label: '借阅中', tone: 'active' }
}

export function loanDueHint(loan: Loan): string {
  if (loan.status === LoanStatus.Returned) {
    return loan.returnDate ? `已于 ${formatDate(loan.returnDate)} 归还` : '已归还'
  }
  const today = toDateOnly(new Date())
  const days = daysBetween(today, loan.dueDate)
  if (days === null) return `应还 ${formatDate(loan.dueDate)}`
  if (days < 0) return `已逾期 ${Math.abs(days)} 天`
  if (days === 0) return '今天到期'
  return `还有 ${days} 天到期`
}

export function padNumber(value: number, length = 2): string {
  return String(value).padStart(length, '0')
}
