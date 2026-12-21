import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useMemo } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import * as commandNames from 'Commands/commandNames';
import useOnCommandFinished from 'Commands/useOnCommandFinished';
import Alert from 'Components/Alert';
import Icon from 'Components/Icon';
import Label from 'Components/Label';
import Button from 'Components/Link/Button';
import Link from 'Components/Link/Link';
import SpinnerButton from 'Components/Link/SpinnerButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { GameFile, PlatformRelease, VerificationStatus } from 'Game/Game';
import { getRegionName } from 'Game/regions';
import { GAMES_KEY } from 'Game/useGames';
import { icons, kinds, sizes } from 'Helpers/Props';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandsSelector from 'Store/Selectors/createCommandsSelector';
import { findCommand, isCommandExecuting } from 'Utilities/Command';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import useRomMLinks from './useRomMLinks';
import styles from './GameFilesModal.css';

const columns: Column[] = [
  { name: 'path', label: () => translate('Path'), isVisible: true },
  { name: 'quality', label: () => translate('Quality'), isVisible: true },
  { name: 'regions', label: () => translate('Region'), isVisible: true },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'verification', label: () => translate('DatCheck'), isVisible: true },
];

const verificationKinds = {
  matched: kinds.SUCCESS,
  mismatch: kinds.DANGER,
  noReference: kinds.DEFAULT,
  notChecked: kinds.DISABLED,
} as const;

function getVerificationName(status: VerificationStatus) {
  switch (status) {
    case 'matched':
      return translate('DatVerified');
    case 'mismatch':
      return translate('DatBadDump');
    case 'noReference':
      return translate('DatNotInDat');
    default:
      return translate('DatNotChecked');
  }
}

function GameFileRow({ file }: { file: GameFile }) {
  return (
    <TableRow>
      <TableRowCell className={styles.path}>
        {file.relativePath}
        {file.fileCount > 1 ? (
          <div className={styles.detail}>
            {translate('CountFiles', { count: file.fileCount })}
            {file.discCount > 1
              ? ` · ${translate('CountDiscs', { count: file.discCount })}`
              : ''}
          </div>
        ) : null}
      </TableRowCell>
      <TableRowCell>{file.quality?.quality?.name}</TableRowCell>
      <TableRowCell>{file.regions.map(getRegionName).join(', ')}</TableRowCell>
      <TableRowCell>{formatBytes(file.size)}</TableRowCell>
      <TableRowCell>
        <Label kind={verificationKinds[file.verification]}>
          {getVerificationName(file.verification)}
        </Label>
        {file.verifiedAgainst ? (
          <div className={styles.detail}>{file.verifiedAgainst}</div>
        ) : null}
      </TableRowCell>
    </TableRow>
  );
}

interface GameFilesModalProps {
  isOpen: boolean;
  gameTitle: string;
  release: PlatformRelease;
  onModalClose: () => void;
}

function GameFilesModal({
  isOpen,
  gameTitle,
  release,
  onModalClose,
}: GameFilesModalProps) {
  const dispatch = useDispatch();
  const queryClient = useQueryClient();
  const commands = useSelector(createCommandsSelector());
  const hasFiles = release.files.length > 0;

  const { data: links = [] } = useRomMLinks(release.id, isOpen && hasFiles);

  const verifyCommand = useMemo(
    () => ({
      name: commandNames.VERIFY_GAME_FILES,
      gameIds: [release.gameId],
    }),
    [release.gameId]
  );

  const isVerifying = isCommandExecuting(findCommand(commands, verifyCommand));

  const refresh = useCallback(() => {
    queryClient.invalidateQueries({ queryKey: [GAMES_KEY] });
  }, [queryClient]);

  useOnCommandFinished(isVerifying, refresh);

  const handleVerifyPress = useCallback(() => {
    dispatch(executeCommand(verifyCommand));
  }, [verifyCommand, dispatch]);

  return (
    <Modal isOpen={isOpen} size={sizes.EXTRA_LARGE} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('GameFilesTitle', {
            title: gameTitle,
            platform: release.platformName,
          })}
        </ModalHeader>

        <ModalBody>
          {hasFiles ? (
            <Table columns={columns}>
              <TableBody>
                {release.files.map((file) => (
                  <GameFileRow key={file.id} file={file} />
                ))}
              </TableBody>
            </Table>
          ) : (
            <Alert kind={kinds.INFO}>{translate('GameFilesNone')}</Alert>
          )}

          {links.length ? (
            <div className={styles.links}>
              {links.map((link) => (
                <Link key={link.url} to={link.url}>
                  <Icon name={icons.EXTERNAL_LINK} />{' '}
                  {translate('OpenInRomM', {
                    server: link.serverName,
                    name: link.name,
                  })}
                </Link>
              ))}
            </div>
          ) : null}
        </ModalBody>

        <ModalFooter>
          <SpinnerButton
            isSpinning={isVerifying}
            isDisabled={!hasFiles}
            onPress={handleVerifyPress}
          >
            {translate('DatVerifyFiles')}
          </SpinnerButton>

          <Button onPress={onModalClose}>{translate('Close')}</Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default GameFilesModal;
