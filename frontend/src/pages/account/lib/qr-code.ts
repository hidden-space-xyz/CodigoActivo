import { renderSVG } from 'uqr'

/**
 * Renders `text` as a QR code and returns it as an SVG data URL for an `<img>` source. Rendering
 * is pure JavaScript, so it also works where no canvas is available.
 */
export function toQrCodeDataUrl(text: string): string {
  const svg = renderSVG(text, { border: 1, ecc: 'M' })
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`
}
