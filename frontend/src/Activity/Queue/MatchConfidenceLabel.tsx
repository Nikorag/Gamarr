import React from 'react';
import Label from 'Components/Label';
import { kinds, sizes } from 'Helpers/Props';
import { Kind } from 'Helpers/Props/kinds';
import translate from 'Utilities/String/translate';

interface MatchConfidenceLabelProps {
  confidence: number;
  overridden: boolean;
  requested: boolean;
  isMatched: boolean;
  ambiguousCandidates?: number;
}

// How a download was tied to a game: picked by the user, grabbed by Gamarr after matching,
// or (for downloads Gamarr didn't grab) only matched by title for display.
function MatchConfidenceLabel({
  confidence,
  overridden,
  requested,
  isMatched,
  ambiguousCandidates = 0,
}: MatchConfidenceLabelProps) {
  if (!isMatched && ambiguousCandidates > 1) {
    return (
      <Label
        kind={kinds.WARNING}
        size={sizes.SMALL}
        title={translate('AmbiguousMatchTooltip', {
          count: ambiguousCandidates,
        })}
      >
        {translate('Ambiguous')}
      </Label>
    );
  }

  if (!isMatched) {
    return (
      <Label kind={kinds.WARNING} size={sizes.SMALL}>
        {translate('NoMatch')}
      </Label>
    );
  }

  if (overridden) {
    return (
      <Label
        kind={kinds.INFO}
        size={sizes.SMALL}
        title={translate('MatchOverriddenTooltip')}
      >
        {translate('Manual')}
      </Label>
    );
  }

  let kind: Kind = kinds.DANGER;

  if (confidence >= 80) {
    kind = kinds.SUCCESS;
  } else if (confidence >= 50) {
    kind = kinds.WARNING;
  }

  return (
    <Label
      kind={kind}
      size={sizes.SMALL}
      outline={!requested}
      title={requested ? undefined : translate('MatchNotGrabbedTooltip')}
    >
      {`${confidence}%`}
    </Label>
  );
}

export default MatchConfidenceLabel;
