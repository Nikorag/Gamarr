const { palette: p, brand } = require('./tokens');

const white = '#fff';
const black = '#000';

module.exports = {
  textColor: p.ink900,
  defaultColor: p.ink900,
  disabledColor: p.ink400,
  dimColor: p.ink500,
  black,
  white,
  offWhite: p.paper50,
  primaryColor: p.violet600,
  selectedColor: p.cyan600,
  successColor: p.green700,
  dangerColor: p.red700,
  warningColor: p.amber700,
  infoColor: p.cyan700,
  purple: brand.primary,
  pink: '#F472B6',
  sonarrBlue: brand.primary,
  gamarrPrimary: brand.primary,
  gamarrSecondary: brand.secondary,
  gamarrGradient: brand.gradient,
  helpTextColor: p.ink500,
  darkGray: p.ink400,
  gray: p.ink300,
  lightGray: p.paper200,
  mediumGray: p.ink300,

  // Theme Colors

  themeBlue: brand.primary,
  themeAlternateBlue: brand.primaryHover,
  themeRed: p.red500,
  themeDarkColor: p.ink900,
  themeLightColor: p.ink800,
  pageBackground: p.paper50,
  pageFooterBackground: p.paper100,

  torrentColor: p.green500,
  usenetColor: p.cyan400,

  // Labels
  inverseLabelColor: p.paper200,
  inverseLabelTextColor: p.ink900,
  disabledLabelColor: p.ink300,
  infoTextColor: white,

  // Links
  defaultLinkHoverColor: p.violet700,
  linkColor: p.violet600,
  linkHoverColor: p.violet700,

  // Header
  pageHeaderBackgroundColor: p.ink950,

  // Sidebar

  sidebarColor: p.ink100,
  sidebarBackgroundColor: p.ink950,
  sidebarActiveBackgroundColor: p.ink800,

  // Toolbar
  toolbarColor: p.ink900,
  toolbarBackgroundColor: p.paper,
  toolbarMenuItemBackgroundColor: p.paper100,
  toolbarMenuItemHoverBackgroundColor: p.paper200,
  toolbarLabelColor: p.ink900,

  // Accents
  borderColor: p.paper200,
  inputBorderColor: p.paper200,
  inputBoxShadowColor: 'rgba(16, 18, 28, 0.06)',
  inputFocusBorderColor: brand.primary,
  inputFocusBoxShadowColor: 'rgba(139, 92, 246, 0.45)',
  inputErrorBorderColor: p.red500,
  inputErrorBoxShadowColor: 'rgba(239, 68, 68, 0.5)',
  inputWarningBorderColor: p.amber500,
  inputWarningBoxShadowColor: 'rgba(245, 158, 11, 0.5)',
  colorImpairedGradient: p.paper200,
  colorImpairedGradientDark: p.ink300,
  colorImpairedDangerGradient: p.red700,
  colorImpairedWarningGradient: p.amber700,
  colorImpairedPrimaryGradient: p.violet700,
  colorImpairedGrayGradient: p.ink400,

  //
  // Buttons

  defaultButtonTextColor: p.ink900,
  defaultBackgroundColor: p.paper,
  defaultBorderColor: p.paper200,
  defaultHoverBackgroundColor: p.paper100,
  defaultHoverBorderColor: p.ink300,

  primaryBackgroundColor: p.violet600,
  primaryBorderColor: p.violet600,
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

  iconButtonDisabledColor: p.ink300,
  iconButtonHoverColor: p.violet600,
  iconButtonHoverLightColor: p.ink500,

  //
  // Modal

  modalBackdropBackgroundColor: 'rgba(16, 18, 28, 0.45)',
  modalBackgroundColor: p.paper,
  modalCloseButtonHoverColor: p.ink500,

  //
  // Menu
  menuItemColor: p.ink900,
  menuItemHoverColor: p.violet600,
  menuItemHoverBackgroundColor: p.paper100,

  //
  // Toolbar

  toobarButtonHoverColor: p.violet600,
  toobarButtonSelectedColor: p.violet600,

  //
  // Scroller

  scrollbarBackgroundColor: p.ink300,
  scrollbarHoverBackgroundColor: p.ink400,

  //
  // Card

  cardBackgroundColor: p.paper,
  cardShadowColor: 'rgba(16, 18, 28, 0.12)',
  cardAlternateBackgroundColor: p.paper50,
  cardCenterBackgroundColor: p.paper100,

  //
  // Alert

  alertDangerBorderColor: p.red500,
  alertDangerBackgroundColor: 'rgba(239, 68, 68, 0.12)',
  alertDangerColor: p.red700,

  alertInfoBorderColor: p.cyan600,
  alertInfoBackgroundColor: 'rgba(34, 211, 238, 0.10)',
  alertInfoColor: p.cyan700,

  alertSuccessBorderColor: p.green500,
  alertSuccessBackgroundColor: 'rgba(34, 197, 94, 0.12)',
  alertSuccessColor: p.green700,

  alertWarningBorderColor: p.amber500,
  alertWarningBackgroundColor: 'rgba(245, 158, 11, 0.12)',
  alertWarningColor: p.amber700,

  //
  // Slider

  sliderAccentColor: p.violet600,

  //
  // Form

  inputBackgroundColor: p.paper,
  inputReadOnlyBackgroundColor: p.paper100,
  inputHoverBackgroundColor: 'rgba(139, 92, 246, 0.12)',
  inputSelectedBackgroundColor: 'rgba(139, 92, 246, 0.08)',
  advancedFormLabelColor: p.amber700,
  disabledCheckInputColor: p.paper200,
  disabledInputColor: p.ink400,

  //
  // Popover

  popoverTitleBackgroundColor: p.paper100,
  popoverTitleBorderColor: p.paper200,
  popoverBodyBackgroundColor: p.paper,
  popoverShadowColor: 'rgba(16, 18, 28, 0.15)',
  popoverArrowBorderColor: p.paper,

  popoverTitleBackgroundInverseColor: p.ink600,
  popoverTitleBorderInverseColor: p.ink500,
  popoverShadowInverseColor: 'rgba(0, 0, 0, 0.4)',
  popoverArrowBorderInverseColor: 'rgba(37, 42, 61, 0.75)',

  //
  // Calendar

  calendarTodayBackgroundColor: p.violet100,
  calendarBackgroundColor: p.paper,
  calendarBorderColor: p.paper200,
  calendarTextDim: p.ink900,
  calendarTextDimAlternate: black,

  calendarFullColorFilter: 'grayscale(90%) contrast(200%) saturate(50%)',

  //
  // Table

  tableRowHoverBackgroundColor: 'rgba(139, 92, 246, 0.08)',

  //
  // Library (legacy series keys kept until the TV views are replaced)

  addSeriesBackgroundColor: p.paper,
  seriesBackgroundColor: p.paper,
  searchIconContainerBackgroundColor: p.paper100,
  collapseButtonBackgroundColor: p.paper,

  seasonBackgroundColor: p.paper,
  episodesBackgroundColor: p.paper50,

  //
  // misc

  progressBarFrontTextColor: white,
  progressBarBackTextColor: white,
  progressBarBackgroundColor: p.ink300,
  logEventsBackgroundColor: p.paper
};
