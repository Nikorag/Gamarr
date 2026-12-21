import React from 'react';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { usePlatforms } from 'Game/useGames';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import PlatformFolderRow from './PlatformFolderRow';

const columns: Column[] = [
  {
    name: 'name',
    label: () => translate('Platform'),
    isVisible: true,
  },
  {
    name: 'emuDeckFolder',
    label: () => translate('EmuDeckFolder'),
    isVisible: true,
  },
  {
    name: 'romMSlug',
    label: () => translate('RomMFolder'),
    isVisible: true,
  },
  {
    name: 'actions',
    label: '',
    isVisible: true,
  },
];

function PlatformFolders() {
  const { data: platforms = [], isLoading, error } = usePlatforms();

  if (isLoading) {
    return <LoadingIndicator />;
  }

  if (error) {
    return <Alert kind={kinds.DANGER}>{translate('PlatformsLoadError')}</Alert>;
  }

  return (
    <>
      <Alert kind={kinds.INFO}>{translate('PlatformFoldersInfo')}</Alert>

      <Table columns={columns}>
        <TableBody>
          {platforms.map((platform) => (
            <PlatformFolderRow key={platform.id} platform={platform} />
          ))}
        </TableBody>
      </Table>
    </>
  );
}

export default PlatformFolders;
