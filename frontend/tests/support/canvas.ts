/** One recorded `fillText` call with the drawing state that applied to it. */
export interface TextDraw {
  readonly text: string
  readonly x: number
  readonly y: number
  readonly font: string
  readonly fillStyle: string
  readonly textAlign: CanvasTextAlign
}

/** One recorded `stroke` call: the points of the current path and the state that applied to it. */
export interface StrokeDraw {
  readonly points: readonly (readonly [number, number])[]
  readonly strokeStyle: string
  readonly lineWidth: number
}

function pixelSize(font: string): number {
  return Number.parseFloat(font.split(' ').find((part) => part.endsWith('px')) ?? '10')
}

/**
 * Minimal recording 2D context for jsdom, which has no canvas backend. Glyph widths are
 * proportional to the pixel size in the current `font`, so layout code that fits, wraps and
 * ellipsizes text behaves deterministically.
 */
export function createFakeContext() {
  const texts: TextDraw[] = []
  const strokes: StrokeDraw[] = []
  const images: { image: unknown; args: number[] }[] = []
  const scales: [number, number][] = []
  let path: [number, number][] = []

  const ctx = {
    font: '10px sans-serif',
    letterSpacing: '0px',
    fillStyle: '#000000',
    strokeStyle: '#000000',
    lineWidth: 1,
    lineCap: 'butt' as CanvasLineCap,
    textAlign: 'start' as CanvasTextAlign,
    textBaseline: 'alphabetic' as CanvasTextBaseline,
    scale: (x: number, y: number) => {
      scales.push([x, y])
    },
    measureText: (text: string) => ({ width: [...text].length * pixelSize(ctx.font) * 0.6 }),
    fillText: (text: string, x: number, y: number) => {
      texts.push({ text, x, y, font: ctx.font, fillStyle: ctx.fillStyle, textAlign: ctx.textAlign })
    },
    fillRect: () => undefined,
    drawImage: (image: unknown, ...args: number[]) => {
      images.push({ image, args })
    },
    beginPath: () => {
      path = []
    },
    moveTo: (x: number, y: number) => {
      path.push([x, y])
    },
    lineTo: (x: number, y: number) => {
      path.push([x, y])
    },
    stroke: () => {
      strokes.push({ points: path, strokeStyle: ctx.strokeStyle, lineWidth: ctx.lineWidth })
    },
    getImageData: () => ({
      width: 2,
      height: 1,
      data: new Uint8ClampedArray([10, 20, 30, 255, 40, 50, 60, 255]),
    }),
  }

  return {
    context: ctx as unknown as CanvasRenderingContext2D,
    texts,
    strokes,
    images,
    scales,
  }
}
