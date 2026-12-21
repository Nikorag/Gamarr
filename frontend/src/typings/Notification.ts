import Provider from './Provider';

interface Notification extends Provider {
  enable: boolean;
  onGrab: boolean;
  onGameAdd: boolean;
  onGameDelete: boolean;
  onHealthIssue: boolean;
  includeHealthWarnings: boolean;
  onHealthRestored: boolean;
  onApplicationUpdate: boolean;
  onManualInteractionRequired: boolean;
  supportsOnGrab: boolean;
  supportsOnGameAdd: boolean;
  supportsOnGameDelete: boolean;
  supportsOnHealthIssue: boolean;
  supportsOnHealthRestored: boolean;
  supportsOnApplicationUpdate: boolean;
  supportsOnManualInteractionRequired: boolean;
  tags: number[];
}

export default Notification;
