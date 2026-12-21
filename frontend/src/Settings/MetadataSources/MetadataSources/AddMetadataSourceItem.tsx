import React, { useCallback } from 'react';
import { useDispatch } from 'react-redux';
import Button from 'Components/Link/Button';
import Link from 'Components/Link/Link';
import { sizes } from 'Helpers/Props';
import { selectMetadataSourceSchema } from 'Store/Actions/settingsActions';
import translate from 'Utilities/String/translate';
import styles from './AddMetadataSourceItem.css';

interface AddMetadataSourceItemProps {
  implementation: string;
  implementationName: string;
  infoLink?: string;
  onMetadataSourceSelect: () => void;
}

function AddMetadataSourceItem({
  implementation,
  implementationName,
  infoLink,
  onMetadataSourceSelect,
}: AddMetadataSourceItemProps) {
  const dispatch = useDispatch();

  const handleMetadataSourceSelect = useCallback(() => {
    dispatch(
      selectMetadataSourceSchema({
        implementation,
        implementationName,
      })
    );

    onMetadataSourceSelect();
  }, [implementation, implementationName, dispatch, onMetadataSourceSelect]);

  return (
    <div className={styles.metadataSource}>
      <Link className={styles.underlay} onPress={handleMetadataSourceSelect} />

      <div className={styles.overlay}>
        <div className={styles.name}>{implementationName}</div>

        <div className={styles.actions}>
          {infoLink ? (
            <Button to={infoLink} size={sizes.SMALL}>
              {translate('MoreInfo')}
            </Button>
          ) : null}
        </div>
      </div>
    </div>
  );
}

export default AddMetadataSourceItem;
