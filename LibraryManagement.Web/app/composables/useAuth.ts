import type { Member, MemberCard, RegisterPayload, UserRole } from '~/types/library'
import { request } from '~/utils/api'

export interface AuthSession {
  token: string
  email: string
  userId: string
  role: UserRole
  expiresAt: number | null
  memberId?: number
  displayName: string
}

interface JwtClaims {
  sub: string
  email: string
  role: UserRole
  expiresAt: number | null
}

const SESSION_KEY = 'astral-folio.session.v1'
const MEMBERS_KEY = 'astral-folio.members.v1'
const ROLE_CLAIM_URI = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role'

export function normalizeEmail(email: string): string {
  return email.trim().toLowerCase()
}

export function decodeJwt(token: string): JwtClaims {
  const segments = token.split('.')
  if (segments.length !== 3) throw new Error('Invalid JWT format')

  const base64 = segments[1]!.replace(/-/g, '+').replace(/_/g, '/')
  const padded = base64.padEnd(Math.ceil(base64.length / 4) * 4, '=')
  const binary = atob(padded)
  const bytes = Uint8Array.from(binary, character => character.charCodeAt(0))
  const payload = JSON.parse(new TextDecoder().decode(bytes)) as Record<string, unknown>

  const rawRole = payload.role ?? payload[ROLE_CLAIM_URI] ?? payload.roles
  const roles = Array.isArray(rawRole) ? rawRole.map(String) : [String(rawRole ?? '')]
  const role: UserRole = roles.some(value => /librarian/i.test(value)) ? 'Librarian' : 'Member'
  if (!roles.some(value => /librarian|member/i.test(value))) throw new Error('JWT does not contain a known role')

  const sub = String(payload.sub ?? payload.nameid ?? '')
  const email = String(payload.email ?? payload.unique_name ?? '')
  const expiresAt = typeof payload.exp === 'number' ? payload.exp * 1000 : null

  return { sub, email, role, expiresAt }
}

function readRegistry(): Record<string, MemberCard> {
  if (!import.meta.client) return {}
  try {
    const raw = localStorage.getItem(MEMBERS_KEY)
    if (!raw) return {}
    const parsed = JSON.parse(raw) as unknown
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) return {}
    return parsed as Record<string, MemberCard>
  } catch {
    return {}
  }
}

export function useAuth() {
  const session = useState<AuthSession | null>('astral.auth.session', () => null)
  const registry = useState<Record<string, MemberCard>>('astral.auth.members', () => ({}))
  const initialized = useState<boolean>('astral.auth.initialized', () => false)

  function persistRegistry(next: Record<string, MemberCard>) {
    if (!import.meta.client) return
    try {
      localStorage.setItem(MEMBERS_KEY, JSON.stringify(next))
    } catch {
      // Storage can be unavailable in private browsing; the in-memory registry still works.
    }
  }

  function persistSession(value: AuthSession | null) {
    if (!import.meta.client) return
    try {
      if (value) localStorage.setItem(SESSION_KEY, JSON.stringify(value))
      else localStorage.removeItem(SESSION_KEY)
    } catch {
      // Ignore storage quota / disabled storage issues.
    }
  }

  function buildSession(token: string): AuthSession {
    const claims = decodeJwt(token)
    const emailKey = normalizeEmail(claims.email)
    const card = claims.role === 'Member' ? registry.value[emailKey] : undefined
    const displayName = claims.role === 'Librarian'
      ? '馆员'
      : card
        ? `${card.firstName} ${card.lastName}`.trim()
        : claims.email.split('@')[0] || '读者'

    return {
      token,
      email: claims.email || emailKey,
      userId: claims.sub,
      role: claims.role,
      expiresAt: claims.expiresAt,
      ...(card ? { memberId: card.id } : {}),
      displayName,
    }
  }

  function init() {
    if (!import.meta.client || initialized.value) return
    initialized.value = true

    registry.value = readRegistry()
    try {
      const raw = localStorage.getItem(SESSION_KEY)
      if (!raw) return
      const stored = JSON.parse(raw) as AuthSession
      if (!stored || typeof stored.token !== 'string') {
        persistSession(null)
        return
      }
      const rebuilt = buildSession(stored.token)
      if (rebuilt.expiresAt !== null && rebuilt.expiresAt <= Date.now()) {
        persistSession(null)
        return
      }
      session.value = rebuilt
      persistSession(rebuilt)
    } catch {
      session.value = null
      persistSession(null)
    }
  }

  async function login(email: string, password: string): Promise<AuthSession> {
    init()
    const token = await request<string>('/api/authentication/login', {
      method: 'POST',
      body: { email: email.trim(), password },
    })
    if (typeof token !== 'string' || token.split('.').length !== 3) {
      throw new Error('服务器未返回有效的登录令牌。')
    }
    const next = buildSession(token)
    session.value = next
    persistSession(next)
    return next
  }

  async function register(payload: RegisterPayload): Promise<{ member: Member; session: AuthSession }> {
    init()
    const member = await request<Member>('/api/authentication/register', {
      method: 'POST',
      body: {
        firstName: payload.firstName.trim(),
        lastName: payload.lastName.trim(),
        email: payload.email.trim(),
        password: payload.password,
      },
    })
    if (!member || typeof member.id !== 'number') throw new Error('服务器未返回有效的读者信息。')

    const card: MemberCard = {
      id: member.id,
      firstName: member.firstName,
      lastName: member.lastName,
      isActive: member.isActive,
      email: normalizeEmail(payload.email),
    }
    const nextRegistry = {
      ...registry.value,
      [card.email]: card,
    }
    registry.value = nextRegistry
    persistRegistry(nextRegistry)

    const nextSession = await login(payload.email, payload.password)
    return { member, session: nextSession }
  }

  /**
   * Stores a freshly registered member card against the current account.
   * The API does not expose a member lookup to members, so the card is kept
   * on this device only after registration.
   */
  function attachMemberCard(card: MemberCard) {
    const email = normalizeEmail(card.email)
    const normalizedCard = { ...card, email }
    const nextRegistry = { ...registry.value, [email]: normalizedCard }
    registry.value = nextRegistry
    persistRegistry(nextRegistry)
    const current = session.value
    if (!current || normalizeEmail(current.email) !== email) return
    session.value = {
      ...current,
      memberId: normalizedCard.id,
      displayName: `${normalizedCard.firstName} ${normalizedCard.lastName}`.trim() || current.displayName,
    }
    persistSession(session.value)
  }

  function logout() {
    session.value = null
    persistSession(null)
  }

  const isAuthenticated = computed(() => Boolean(session.value))
  const isLibrarian = computed(() => session.value?.role === 'Librarian')
  const isMember = computed(() => session.value?.role === 'Member')
  const initials = computed(() => {
    if (!session.value) return ''
    if (session.value.role === 'Librarian') return '馆'
    return session.value.displayName.trim().slice(0, 1).toUpperCase() || '读'
  })
  const roleLabel = computed(() => session.value?.role === 'Librarian' ? '馆员' : '读者')

  return {
    session,
    registry,
    initialized,
    isAuthenticated,
    isLibrarian,
    isMember,
    initials,
    roleLabel,
    init,
    login,
    register,
    attachMemberCard,
    logout,
  }
}
