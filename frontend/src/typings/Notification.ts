import Provider from './Provider';

interface Notification extends Provider {
  enable: boolean;
  onGrab: boolean;
  onGameAdd: boolean;
  onGameDelete: boolean;
  onImport: boolean;
  onUpgrade: boolean;
  onHealthIssue: boolean;
  includeHealthWarnings: boolean;
  onHealthRestored: boolean;
  onApplicationUpdate: boolean;
  onManualInteractionRequired: boolean;
  supportsOnGrab: boolean;
  supportsOnGameAdd: boolean;
  supportsOnGameDelete: boolean;
  supportsOnImport: boolean;
  supportsOnUpgrade: boolean;
  supportsOnHealthIssue: boolean;
  supportsOnHealthRestored: boolean;
  supportsOnApplicationUpdate: boolean;
  supportsOnManualInteractionRequired: boolean;
  tags: number[];
}

export default Notification;
