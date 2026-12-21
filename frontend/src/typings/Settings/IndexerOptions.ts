export default interface IndexerOptions {
  minimumAge: number;
  retention: number;
  maximumSize: number;
  rssSyncInterval: number;
  matchConfidenceThreshold: number;
  searchQueryTemplates: string;
  searchQueryTemplateTokens: string[];
  scheduledSearchInterval: number;
}
