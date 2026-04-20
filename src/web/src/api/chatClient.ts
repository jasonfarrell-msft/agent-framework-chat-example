let cachedBaseUrl: string | null = null;

async function getBaseUrl(): Promise<string> {
  if (cachedBaseUrl !== null) return cachedBaseUrl;
  try {
    const res = await fetch('/config.json', { cache: 'no-store' });
    if (res.ok) {
      const cfg = await res.json();
      cachedBaseUrl = cfg.apiBaseUrl ?? '';
      return cachedBaseUrl!;
    }
  } catch {
    // ignore — fall through to empty (proxy in dev)
  }
  cachedBaseUrl = '';
  return cachedBaseUrl;
}

export interface ChatMessage {
  id?: string;
  role: 'user' | 'assistant' | 'system';
  content: string;
  createdAt?: string;
}

export async function createThread(): Promise<string> {
  const base = await getBaseUrl();
  const res = await fetch(`${base}/api/threads`, { method: 'POST' });
  if (!res.ok) throw new Error(`createThread failed: ${res.status}`);
  const { threadId } = await res.json();
  return threadId;
}

export async function getMessages(threadId: string): Promise<ChatMessage[]> {
  const base = await getBaseUrl();
  const res = await fetch(`${base}/api/threads/${encodeURIComponent(threadId)}/messages`);
  if (!res.ok) throw new Error(`getMessages failed: ${res.status}`);
  return await res.json();
}

/**
 * Streams assistant deltas. `onDelta` is invoked for each chunk.
 * Returns a promise that resolves with the full assistant text when the stream ends.
 */
export async function sendMessageStream(
  threadId: string,
  content: string,
  onDelta: (chunk: string) => void,
  signal?: AbortSignal
): Promise<string> {
  const base = await getBaseUrl();
  const res = await fetch(`${base}/api/threads/${encodeURIComponent(threadId)}/messages`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'Accept': 'text/event-stream' },
    body: JSON.stringify({ content }),
    signal
  });
  if (!res.ok || !res.body) throw new Error(`sendMessage failed: ${res.status}`);

  const reader = res.body.getReader();
  const decoder = new TextDecoder('utf-8');
  let buffer = '';
  let full = '';

  while (true) {
    const { value, done } = await reader.read();
    if (done) break;
    buffer += decoder.decode(value, { stream: true });

    // Parse SSE: events separated by \n\n; lines may be `event:` / `data:`
    let idx;
    while ((idx = buffer.indexOf('\n\n')) >= 0) {
      const raw = buffer.slice(0, idx);
      buffer = buffer.slice(idx + 2);
      const lines = raw.split('\n');
      let event = 'message';
      let data = '';
      for (const ln of lines) {
        if (ln.startsWith('event:')) event = ln.slice(6).trim();
        else if (ln.startsWith('data:')) data += ln.slice(5).trim();
      }
      if (event === 'done') return full;
      if (data) {
        try {
          const obj = JSON.parse(data);
          if (typeof obj.delta === 'string') {
            full += obj.delta;
            onDelta(obj.delta);
          }
        } catch {
          // ignore malformed chunk
        }
      }
    }
  }
  return full;
}
