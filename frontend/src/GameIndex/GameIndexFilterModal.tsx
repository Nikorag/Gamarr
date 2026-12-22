import React from 'react';
import FilterModal, { FilterModalProps } from 'Components/Filter/FilterModal';
import Game from 'Game/Game';
import { CUSTOM_FILTER_TYPE, filterBuilderProps } from './gameIndexFilters';

type GameIndexFilterModalProps = Omit<
  FilterModalProps<Game>,
  'customFilterType' | 'filterBuilderProps'
>;

// Sonarr's custom filter builder over the library's games.
function GameIndexFilterModal(props: GameIndexFilterModalProps) {
  return (
    <FilterModal<Game>
      {...props}
      customFilterType={CUSTOM_FILTER_TYPE}
      filterBuilderProps={filterBuilderProps}
    />
  );
}

export default GameIndexFilterModal;
