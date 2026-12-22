import React, { useEffect } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { createSelector } from 'reselect';
import AppState from 'App/State/AppState';
import { fetchDownloadClients } from 'Store/Actions/settingsActions';
import { Protocol } from 'typings/DownloadClient';
import { EnhancedSelectInputChanged } from 'typings/inputs';
import sortByProp from 'Utilities/Array/sortByProp';
import translate from 'Utilities/String/translate';
import EnhancedSelectInput, {
  EnhancedSelectInputProps,
  EnhancedSelectInputValue,
} from './EnhancedSelectInput';

function createDownloadClientsSelector(
  includeAny: boolean,
  protocol: Protocol,
  indexerId: number
) {
  return createSelector(
    (state: AppState) => state.settings.downloadClients,
    (state: AppState) => state.settings.indexers.items,
    (downloadClients, indexers) => {
      const { isFetching, isPopulated, error, items } = downloadClients;

      // A Direct client is paired with one indexer, so clients other indexers already use aren't offered.
      const pairedElsewhere = new Set(
        protocol === 'direct'
          ? indexers
              .filter((i) => i.protocol === 'direct' && i.id !== indexerId)
              .map((i) => i.downloadClientId)
          : []
      );

      const filteredItems = items.filter(
        (item) => item.protocol === protocol && !pairedElsewhere.has(item.id)
      );

      const values = filteredItems
        .sort(sortByProp('name'))
        .map((downloadClient) => {
          return {
            key: downloadClient.id,
            value: downloadClient.name,
            hint: `(${downloadClient.id})`,
          };
        });

      if (includeAny) {
        values.unshift({
          key: 0,
          value: `(${translate('Any')})`,
          hint: '',
        });
      }

      return {
        isFetching,
        isPopulated,
        error,
        values,
      };
    }
  );
}

export interface DownloadClientSelectInputProps
  extends Omit<
    EnhancedSelectInputProps<EnhancedSelectInputValue<number>, number>,
    'values'
  > {
  name: string;
  value: number;
  includeAny?: boolean;
  protocol?: Protocol;
  // The indexer being edited, for Direct clients: clients paired with other indexers are left out.
  indexerId?: number;
  onChange: (change: EnhancedSelectInputChanged<number>) => void;
}

function DownloadClientSelectInput({
  includeAny = false,
  protocol = 'torrent',
  indexerId = 0,
  ...otherProps
}: DownloadClientSelectInputProps) {
  const dispatch = useDispatch();
  const { isFetching, isPopulated, values } = useSelector(
    createDownloadClientsSelector(includeAny, protocol, indexerId)
  );

  useEffect(() => {
    if (!isPopulated) {
      dispatch(fetchDownloadClients());
    }
  }, [isPopulated, dispatch]);

  return (
    <EnhancedSelectInput
      {...otherProps}
      isFetching={isFetching}
      values={values}
    />
  );
}

export default DownloadClientSelectInput;
