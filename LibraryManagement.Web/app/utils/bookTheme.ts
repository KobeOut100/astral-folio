export type CoverTheme = 'midnight' | 'forest' | 'ember' | 'parchment' | 'cosmos'

export const coverThemes: CoverTheme[] = ['midnight', 'forest', 'ember', 'parchment', 'cosmos']

export function getCoverTheme(title: string, id = 0): CoverTheme {
  let hash = id * 31
  for (let index = 0; index < title.length; index += 1) {
    hash = (hash * 33 + title.charCodeAt(index)) >>> 0
  }
  return coverThemes[hash % coverThemes.length] ?? 'midnight'
}

export function titleLengthClass(title: string): 'xs' | 'sm' | 'md' | 'lg' {
  const length = [...title.trim()].length
  if (length > 28) return 'xs'
  if (length > 17) return 'sm'
  if (length > 9) return 'md'
  return 'lg'
}

export function coverMonogram(title: string): string {
  const words = title.trim().split(/\s+/).filter(Boolean)
  if (words.length >= 2) {
    return `${words[0]![0] ?? ''}${words[words.length - 1]![0] ?? ''}`.toUpperCase()
  }
  return [...title.trim()].slice(0, 2).join('').toUpperCase()
}
