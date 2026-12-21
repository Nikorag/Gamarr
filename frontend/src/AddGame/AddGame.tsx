import React, { useCallback, useEffect, useState } from 'react';
import Alert from 'Components/Alert';
import TextInput from 'Components/Form/TextInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import { useGameLookup, useGames } from 'Game/useGames';
import useDebounce from 'Helpers/Hooks/useDebounce';
import useQueryParams from 'Helpers/Hooks/useQueryParams';
import { icons, kinds } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import AddGameSearchResult from './AddGameSearchResult';
import styles from './AddGame.css';

function AddGame() {
  const { term: initialTerm = '' } = useQueryParams<{ term: string }>();
  const [term, setTerm] = useState(initialTerm);
  const query = useDebounce(term.trim(), term ? 400 : 0);

  const { data: games = [] } = useGames();
  const { isFetching, error, data = [] } = useGameLookup(query);

  const handleSearchInputChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setTerm(value);
    },
    []
  );

  const handleClearPress = useCallback(() => {
    setTerm('');
  }, []);

  useEffect(() => {
    setTerm(initialTerm);
  }, [initialTerm]);

  const isSearching = isFetching || (term.trim() !== query && !!term.trim());

  return (
    <PageContent title={translate('AddGame')}>
      <PageContentBody>
        <div className={styles.searchContainer}>
          <div className={styles.searchIconContainer}>
            <Icon name={icons.SEARCH} size={20} />
          </div>

          <TextInput
            className={styles.searchInput}
            name="gameLookup"
            value={term}
            placeholder={translate('AddGameSearchPlaceholder')}
            autoFocus={true}
            onChange={handleSearchInputChange}
          />

          <Button
            className={styles.clearLookupButton}
            onPress={handleClearPress}
          >
            <Icon name={icons.REMOVE} size={20} />
          </Button>
        </div>

        {isSearching ? <LoadingIndicator /> : null}

        {!isSearching && error ? (
          <div className={styles.message}>
            <div className={styles.helpText}>{translate('AddGameError')}</div>
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(error, translate('AddGameError'))}
            </Alert>
            {error.statusCode === 503 ? (
              <Button to="/settings/metadatasources" kind={kinds.PRIMARY}>
                {translate('MetadataSources')}
              </Button>
            ) : null}
          </div>
        ) : null}

        {!isSearching && !error && data.length ? (
          <div className={styles.searchResults}>
            {data.map((item) => (
              <AddGameSearchResult
                key={`${item.source}:${item.sourceId}`}
                game={item}
              />
            ))}
          </div>
        ) : null}

        {!isSearching && !error && !data.length && query ? (
          <div className={styles.message}>
            <div className={styles.noResults}>
              {translate('CouldNotFindResults', { term: query })}
            </div>
            <div className={styles.examples}>
              {translate('AddGameSearchHelpText')}
            </div>
          </div>
        ) : null}

        {term ? null : (
          <div className={styles.message}>
            <div className={styles.helpText}>
              {translate('AddGameHelpText')}
            </div>
            <div className={styles.examples}>
              {translate('AddGameSearchHelpText')}
            </div>
          </div>
        )}

        {!term && !games.length ? (
          <div className={styles.message}>
            <div className={styles.noGamesText}>
              {translate('NoGamesHaveBeenAdded')}
            </div>
          </div>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default AddGame;
