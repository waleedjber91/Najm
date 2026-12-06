/**
 * A swatch for a vehicle colour, guessed from its English name (the colour list has names only, no colour
 * value). Unknown names get no swatch.
 */
const swatches: [RegExp, string][] = [
  [/white|pearl/i, '#F8FAFC'],
  [/black/i, '#111827'],
  [/silver/i, '#C0C6CE'],
  [/gr[ae]y|graphite/i, '#6B7280'],
  [/red|maroon|burgundy/i, '#DC2626'],
  [/blue|navy/i, '#2563EB'],
  [/green/i, '#16A34A'],
  [/brown|bronze/i, '#7C4A21'],
  [/beige|champagne/i, '#E8D9B5'],
  [/gold/i, '#D4A017'],
  [/yellow/i, '#FACC15'],
  [/orange/i, '#F97316'],
  [/purple|violet/i, '#7C3AED'],
];

export function colorSwatch(nameEn: string): string | null {
  return swatches.find(([re]) => re.test(nameEn))?.[1] ?? null;
}
