import React from 'react';
import SeriesImage, { SeriesImageProps } from 'Series/SeriesImage';

// Neutral box-art placeholder: a D-pad on the card colour, 3:4.
const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 300 400"><rect width="300" height="400" fill="#252A3D"/><path d="M135 160h30v40h40v30h-40v40h-30v-40H95v-30h40z" fill="#343A50"/></svg>`;

const posterPlaceholder = `data:image/svg+xml;base64,${btoa(svg)}`;

interface GamePosterProps
  extends Omit<SeriesImageProps, 'coverType' | 'placeholder'> {
  size?: 250 | 500;
}

function GamePoster({ size = 250, ...otherProps }: GamePosterProps) {
  return (
    <SeriesImage
      {...otherProps}
      size={size}
      coverType="poster"
      placeholder={posterPlaceholder}
    />
  );
}

export default GamePoster;
