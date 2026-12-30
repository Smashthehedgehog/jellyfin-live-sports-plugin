import { useEffect, useState } from 'react';
import { getSources, hasOwnSession, type Source } from '../services/api';

interface Props {
  refreshedAt?: string;
  onRefresh: () => Promise<boolean>;
  onSignOut: () => void;
}

export function Settings({ refreshedAt, onRefresh, onSignOut }: Props) {
  const [sources, setSources] = useState<Source[]>();
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    getSources().then(setSources, () => setNote('The source list could not be loaded.'));
  }, [refreshedAt]);

  const refresh = async () => {
    setBusy(true);
    try {
      setNote((await onRefresh()) ? 'Games refreshed.' : 'Games were refreshed moments ago. Try again in half a minute.');
    } catch {
      setNote('The refresh did not go through. Try again.');
    }
    setBusy(false);
  };

  return (
    <>
      <h1>Settings</h1>
      <section>
        <h2>Sources</h2>
        {sources && !sources.length && <p>No source is set up yet. A Jellyfin administrator can add one under Dashboard, Plugins, Sports Center.</p>}
        <ul className="sources">
          {(sources || []).map((source) => (
            <li key={source.name}>
              <strong>{source.name}</strong>
              <span>{source.active ? 'In use' : source.lastError || (source.lastSuccess ? 'Working, on standby' : 'On standby')}</span>
            </li>
          ))}
        </ul>
        <p className="quiet">{refreshedAt ? `Last updated ${new Date(refreshedAt).toLocaleString()}` : 'Not updated yet'}</p>
        <button className="button" onClick={refresh} disabled={busy} data-autofocus>
          {busy ? 'Refreshing…' : 'Refresh games'}
        </button>
        <p role="status">{note}</p>
      </section>
      <section>
        <h2>Account</h2>
        {hasOwnSession() ? (
          <button className="button button-quiet" onClick={onSignOut}>
            Sign out
          </button>
        ) : (
          <p>You are signed in through Jellyfin in this browser.</p>
        )}
      </section>
    </>
  );
}
