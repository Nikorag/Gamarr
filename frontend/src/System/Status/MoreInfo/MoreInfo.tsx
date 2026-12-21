import React from 'react';
import DescriptionList from 'Components/DescriptionList/DescriptionList';
import DescriptionListItemDescription from 'Components/DescriptionList/DescriptionListItemDescription';
import DescriptionListItemTitle from 'Components/DescriptionList/DescriptionListItemTitle';
import FieldSet from 'Components/FieldSet';
import Link from 'Components/Link/Link';
import gamarrLinks from 'Utilities/gamarrLinks';
import translate from 'Utilities/String/translate';

function MoreInfo() {
  return (
    <FieldSet legend={translate('MoreInfo')}>
      <DescriptionList>
        <DescriptionListItemTitle>
          {translate('HomePage')}
        </DescriptionListItemTitle>
        <DescriptionListItemDescription>
          <Link to={gamarrLinks.repository}>github.com/Nikorag/gamarr</Link>
        </DescriptionListItemDescription>

        <DescriptionListItemTitle>
          {translate('Documentation')}
        </DescriptionListItemTitle>
        <DescriptionListItemDescription>
          <Link to={gamarrLinks.docs}>github.com/Nikorag/gamarr/docs</Link>
        </DescriptionListItemDescription>

        <DescriptionListItemTitle>
          {translate('BugReportsAndFeatureRequests')}
        </DescriptionListItemTitle>
        <DescriptionListItemDescription>
          <Link to={gamarrLinks.issues}>github.com/Nikorag/gamarr/issues</Link>
        </DescriptionListItemDescription>

        <DescriptionListItemTitle>
          {translate('BasedOn')}
        </DescriptionListItemTitle>
        <DescriptionListItemDescription>
          <Link to={gamarrLinks.upstream}>
            Sonarr (github.com/Sonarr/Sonarr)
          </Link>
        </DescriptionListItemDescription>
      </DescriptionList>
    </FieldSet>
  );
}

export default MoreInfo;
