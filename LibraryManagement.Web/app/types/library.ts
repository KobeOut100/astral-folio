export type UserRole = 'Member' | 'Librarian'

export interface BookAuthor {
  id: number
  firstName: string
  lastName: string
}

export interface Book {
  id: number
  title: string
  availableCopies: number
  totalCopies: number
  categoryId: number
  categoryName: string
  authors: BookAuthor[]
}

export interface Category {
  id: number
  name: string
}

export interface Member {
  id: number
  firstName: string
  lastName: string
  isActive: boolean
}

export interface MemberCard extends Member {
  email: string
}

/** The API serializes the LoanStatus enum as its numeric value. */
export const LoanStatus = {
  Active: 0,
  Returned: 1,
  Overdue: 2,
} as const

export type LoanStatusValue = (typeof LoanStatus)[keyof typeof LoanStatus]

export interface Loan {
  id: number
  bookId: number
  bookTitle: string
  memberId: number
  memberFirstName: string
  memberLastName: string
  loanDate: string
  dueDate: string
  returnDate: string | null
  status: LoanStatusValue
}

export interface CreateLoanPayload {
  bookId: number
  memberId: number
  loanDate: string
  dueDate: string
}

export interface RegisterPayload {
  firstName: string
  lastName: string
  email: string
  password: string
}

export interface ApiProblem {
  title?: string
  detail?: string
  message?: string
  errors?: Record<string, string[]>
  [key: string]: unknown
}
