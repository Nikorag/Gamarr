import { useEffect, useRef } from 'react';

// Calls onDone when a command that was running finishes.
function useOnCommandFinished(isExecuting: boolean, onDone: () => void) {
  const wasExecuting = useRef(isExecuting);

  useEffect(() => {
    if (wasExecuting.current && !isExecuting) {
      onDone();
    }

    wasExecuting.current = isExecuting;
  }, [isExecuting, onDone]);
}

export default useOnCommandFinished;
