import Provider from './Provider';

interface MetadataSource extends Provider {
  enableSearch: boolean;
  enableRefresh: boolean;
  supportsSearch: boolean;
  priority: number;
  tags: number[];
}

export default MetadataSource;
