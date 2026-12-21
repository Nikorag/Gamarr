const { palette: p, brand } = require('./tokens');

const white = '#fff';
const black = '#000';

module.exports = {
  textColor: p.ink50,
  defaultColor: p.ink50,
  disabledColor: p.ink400,
  dimColor: p.ink400,
  black,
  white,
  offWhite: p.ink50,
  primaryColor: brand.primary,
  selectedColor: p.cyan400,
  successColor: p.green500,
  dangerColor: p.red500,
  warningColor: p.amber500,
  infoColor: p.cyan400,
  purple: brand.primary,
  pink: '#F472B6',
  sonarrBlue: brand.primary,
  gamarrPrimary: brand.primary,
  gamarrSecondary: brand.secondary,
  gamarrGradient: brand.gradient,
  helpTextColor: p.ink300,
  darkGray: p.ink400,
  gray: p.ink300,
  lightGray: p.ink100,
  mediumGray: p.ink300,

  // Theme Colors

  themeBlue: brand.primary,
  themeAlternateBlue: brand.primaryHover,
  themeRed: p.red500,
  themeDarkColor: p.ink800,
  themeLightColor: p.ink700,
  pageBackground: p.ink900,
  pageFooterBackground: 'rgba(0, 0, 0, .25)',

  torrentColor: p.green500,
  usenetColor: p.cyan400,

  // Labels
  inverseLabelColor: p.ink600,
  inverseLabelTextColor: p.ink50,
  disabledLabelColor: p.ink500,
  infoTextColor: white,

  // Links
  defaultLinkHoverColor: white,
  linkColor: p.violet300,
  linkHoverColor: p.cyan400,

  // Header
  pageHeaderBackgroundColor: p.ink950,

  // Sidebar

  sidebarColor: p.ink100,
  sidebarBackgroundColor: p.ink950,
  sidebarActiveBackgroundColor: p.ink800,

  // Toolbar
  toolbarColor: p.ink100,
  toolbarBackgroundColor: p.ink800,
  toolbarMenuItemBackgroundColor: p.ink700,
  toolbarMenuItemHoverBackgroundColor: p.ink600,
  toolbarLabelColor: p.ink100,

  // Accents
  borderColor: p.ink600,
  inputBorderColor: p.ink600,
  inputBoxShadowColor: 'rgba(0, 0, 0, 0.2)',
  inputFocusBorderColor: brand.primary,
  inputFocusBoxShadowColor: 'rgba(139, 92, 246, 0.45)',
  inputErrorBorderColor: p.red500,
  inputErrorBoxShadowColor: 'rgba(239, 68, 68, 0.5)',
  inputWarningBorderColor: p.amber500,
  inputWarningBoxShadowColor: 'rgba(245, 158, 11, 0.5)',
  colorImpairedGradient: p.ink500,
  colorImpairedGradientDark: p.ink700,
  colorImpairedDangerGradient: p.red700,
  colorImpairedWarningGradient: p.amber700,
  colorImpairedPrimaryGradient: p.violet700,
  colorImpairedGrayGradient: p.ink400,

  //
  // Buttons

  defaultButtonTextColor: p.ink50,
  defaultBackgroundColor: p.ink700,
  defaultBorderColor: p.ink600,
  defaultHoverBackgroundColor: p.ink600,
  defaultHoverBorderColor: p.ink500,

  // Filled buttons use the hover shade as their base: white on #8B5CF6 is only 4.2:1.
  primaryBackgroundColor: brand.primaryHover,
  primaryBorderColor: brand.primaryHover,
  primaryHoverBackgroundColor: p.violet700,
  primaryHoverBorderColor: p.violet700,

  successBackgroundColor: p.green700,
  successBorderColor: p.green700,
  successHoverBackgroundColor: '#166534',
  successHoverBorderColor: '#166534',

  warningBackgroundColor: p.amber700,
  warningBorderColor: p.amber700,
  warningHoverBackgroundColor: '#92400E',
  warningHoverBorderColor: '#92400E',

  dangerBackgroundColor: p.red700,
  dangerBorderColor: p.red700,
  dangerHoverBackgroundColor: '#991B1B',
  dangerHoverBorderColor: '#991B1B',

  iconButtonDisabledColor: p.ink500,
  iconButtonHoverColor: p.cyan400,
  iconButtonHoverLightColor: p.ink100,

  //
  // Modal

  modalBackdropBackgroundColor: 'rgba(5, 6, 12, 0.7)',
  modalBackgroundColor: p.ink800,
  modalCloseButtonHoverColor: p.ink300,

  //
  // Menu
  menuItemColor: p.ink100,
  menuItemHoverColor: p.cyan400,
  menuItemHoverBackgroundColor: p.ink700,

  //
  // Toolbar

  toobarButtonHoverColor: p.cyan400,
  toobarButtonSelectedColor: p.cyan400,

  //
  // Scroller

  scrollbarBackgroundColor: p.ink600,
  scrollbarHoverBackgroundColor: p.ink500,

  //
  // Card

  cardBackgroundColor: p.ink800,
  cardShadowColor: 'rgba(0, 0, 0, 0.45)',
  cardAlternateBackgroundColor: p.ink700,
  cardCenterBackgroundColor: p.ink900,

  //
  // Alert

  alertDangerBorderColor: p.red500,
  alertDangerBackgroundColor: 'rgba(239, 68, 68, 0.12)',
  alertDangerColor: p.ink50,

  alertInfoBorderColor: p.cyan600,
  alertInfoBackgroundColor: 'rgba(34, 211, 238, 0.10)',
  alertInfoColor: p.ink50,

  alertSuccessBorderColor: p.green500,
  alertSuccessBackgroundColor: 'rgba(34, 197, 94, 0.12)',
  alertSuccessColor: p.ink50,

  alertWarningBorderColor: p.amber500,
  alertWarningBackgroundColor: 'rgba(245, 158, 11, 0.12)',
  alertWarningColor: p.ink50,

  //
  // Slider

  sliderAccentColor: brand.primary,

  //
  // Form

  inputBackgroundColor: p.ink900,
  inputReadOnlyBackgroundColor: p.ink950,
  inputHoverBackgroundColor: 'rgba(139, 92, 246, 0.12)',
  inputSelectedBackgroundColor: 'rgba(139, 92, 246, 0.08)',
  advancedFormLabelColor: p.amber500,
  disabledCheckInputColor: p.ink500,
  disabledInputColor: p.ink400,

  //
  // Popover

  popoverTitleBackgroundColor: p.ink700,
  popoverTitleBorderColor: p.ink600,
  popoverBodyBackgroundColor: p.ink800,
  popoverShadowColor: 'rgba(0, 0, 0, 0.4)',
  popoverArrowBorderColor: p.ink800,

  popoverTitleBackgroundInverseColor: p.ink600,
  popoverTitleBorderInverseColor: p.ink500,
  popoverShadowInverseColor: 'rgba(0, 0, 0, 0.4)',
  popoverArrowBorderInverseColor: 'rgba(37, 42, 61, 0.75)',

  //
  // Calendar

  calendarTodayBackgroundColor: p.ink700,
  calendarBackgroundColor: p.ink800,
  calendarBorderColor: p.ink600,
  calendarTextDim: p.ink100,
  calendarTextDimAlternate: white,

  calendarFullColorFilter: 'grayscale(90%) contrast(200%) saturate(50%)',

  //
  // Table

  tableRowHoverBackgroundColor: 'rgba(139, 92, 246, 0.08)',

  //
  // Library (legacy series keys kept until the TV views are replaced)

  addSeriesBackgroundColor: p.ink800,
  seriesBackgroundColor: p.ink800,
  searchIconContainerBackgroundColor: p.ink700,
  collapseButtonBackgroundColor: p.ink800,

  seasonBackgroundColor: p.ink700,
  episodesBackgroundColor: p.ink800,

  //
  // misc

  progressBarFrontTextColor: white,
  progressBarBackTextColor: white,
  progressBarBackgroundColor: p.ink600,
  logEventsBackgroundColor: p.ink800
};
