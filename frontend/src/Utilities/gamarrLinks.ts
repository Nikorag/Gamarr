// Every user-facing link to Gamarr's project and documentation.
// Keep in step with NzbDrone.Common/GamarrLinks.cs.
const repository = 'https://github.com/Nikorag/gamarr';
const docs = `${repository}/blob/main/docs`;
const settings = `${docs}/user-guide/settings.md`;
const troubleshooting = `${docs}/troubleshooting.md`;

const gamarrLinks = {
  repository,
  issues: `${repository}/issues`,
  releases: `${repository}/releases`,
  docs,
  upstream: 'https://github.com/Sonarr/Sonarr',
  customFormats: `${settings}#custom-formats`,
  updates: `${settings}#updates`,
  remotePathMappings: `${settings}#remote-path-mappings`,
  forcedAuthentication: `${troubleshooting}#authentication-is-required`,
  remoteFiles: `${troubleshooting}#gamarr-cannot-see-files-on-a-network-drive`,
  lockedOut: `${troubleshooting}#i-am-locked-out`,
};

export default gamarrLinks;
