import React from 'react';
import styles from './LoadingMessage.css';

const messages = [
  'Blowing on the cartridge...',
  'Inserting disc 2 of 4...',
  'Rewinding the save state...',
  'Calibrating the D-pad...',
  'Waiting for the memory card...',
  'Now loading. Please do not switch off the console.',
  'Collecting all the coins...',
  'Checking for verified dumps...',
  'Sorting the shelf by release year...',
  'Press Start to continue',
  'Mapping platforms to folders...',
  'Polishing the cover art...',
  'Defragmenting the library...',
];

let message: string | null = null;

function LoadingMessage() {
  if (!message) {
    const index = Math.floor(Math.random() * messages.length);
    message = messages[index];
  }

  return <div className={styles.loadingMessage}>{message}</div>;
}

export default LoadingMessage;
