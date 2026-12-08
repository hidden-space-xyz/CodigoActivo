const HEX_COLOR = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i

/** Perceived brightness from 0 (black) to 1 (white); expects a 6-digit `#rrggbb` value. */
export function hexLuminance(hex: string): number {
  const red = Number.parseInt(hex.slice(1, 3), 16)
  const green = Number.parseInt(hex.slice(3, 5), 16)
  const blue = Number.parseInt(hex.slice(5, 7), 16)
  return (0.299 * red + 0.587 * green + 0.114 * blue) / 255
}

/** Trims and expands `#rgb` to `#rrggbb`, keeping case; `null` for empty or non-hex input. */
export function normalizeHexColor(input?: string | null): string | null {
  if (!input) return null
  const value = input.trim()
  if (!HEX_COLOR.test(value)) return null
  if (value.length === 4) {
    return `#${value
      .slice(1)
      .split('')
      .map((channel) => channel + channel)
      .join('')}`
  }
  return value
}

/** Color a tag starts with until another one is chosen. */
export const DEFAULT_TAG_COLOR = '#6366F1'

/** Writes a color as `#` followed by its hex digits. */
export function toHexColor(color: string): string {
  return `#${color.replace(/^#/, '')}`
}
