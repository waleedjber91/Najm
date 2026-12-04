import { Button } from '@mantine/core';
import { IconDownload } from '@tabler/icons-react';
import { useState } from 'react';
import { download } from '../api/client';
import { notifyError } from '../lib/feedback';

/** A button that downloads a CSV export with the admin's session. */
export function DownloadButton({ path, fileName, label }: { path: string; fileName: string; label: string }) {
  const [busy, setBusy] = useState(false);
  return (
    <Button
      variant="default"
      leftSection={<IconDownload size={16} />}
      loading={busy}
      onClick={() => {
        setBusy(true);
        download(path, fileName)
          .catch(notifyError)
          .finally(() => setBusy(false));
      }}
    >
      {label}
    </Button>
  );
}
