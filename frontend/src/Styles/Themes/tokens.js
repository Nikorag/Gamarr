// Gamarr design tokens. Themes map these onto the semantic variables the components use;
// components should never hardcode colours.
const palette = {
  violet500: '#8B5CF6',
  violet600: '#7C3AED',
  violet700: '#6D28D9',
  violet300: '#C4B5FD',
  violet100: '#EDE9FE',
  cyan400: '#22D3EE',
  cyan600: '#0891B2',
  cyan700: '#0E7490',

  ink950: '#0B0D15',
  ink900: '#10121C',
  ink800: '#1C2030',
  ink700: '#252A3D',
  ink600: '#343A50',
  ink500: '#4A5170',
  ink400: '#6B7192',
  ink300: '#A5A8BE',
  ink100: '#E4E5EE',
  ink50: '#F5F3FF',

  paper: '#FFFFFF',
  paper50: '#F7F7FB',
  paper100: '#EEEEF5',
  paper200: '#DFE0EA',

  green500: '#22C55E',
  green700: '#15803D',
  amber500: '#F59E0B',
  amber700: '#B45309',
  red500: '#EF4444',
  red700: '#B91C1C'
};

const brand = {
  primary: palette.violet500,
  primaryHover: palette.violet600,
  secondary: palette.cyan400,
  gradient: `linear-gradient(135deg, ${palette.violet500} 0%, ${palette.violet600} 55%, ${palette.cyan400} 100%)`
};

module.exports = { palette, brand };
