import { useEffect, useRef, useState } from 'react';
import { ChatWindow } from './components/ChatWindow';
import { Composer } from './components/Composer';
import { createThread, getMessages, sendMessageStream, type ChatMessage } from './api/chatClient';

const STORAGE_KEY = 'af-chat-poc.threadId';

export function App() {
  const [threadId, setThreadId] = useState<string | null>(null);
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [busy, setBusy] = useState(false);
  const scrollRef = useRef<HTMLDivElement>(null);

  // Restore existing thread (if any) on first render. Don't block input on this.
  useEffect(() => {
    (async () => {
      const tid = localStorage.getItem(STORAGE_KEY);
      if (!tid) return;
      try {
        const prior = await getMessages(tid);
        setMessages(prior);
        setThreadId(tid);
      } catch (e) {
        console.warn('Could not restore thread', tid, e);
        localStorage.removeItem(STORAGE_KEY);
      }
    })();
  }, []);

  async function ensureThread(): Promise<string> {
    if (threadId) return threadId;
    const tid = await createThread();
    localStorage.setItem(STORAGE_KEY, tid);
    setThreadId(tid);
    return tid;
  }

  async function handleSend(text: string) {
    setBusy(true);
    setMessages(prev => [...prev, { role: 'user', content: text }, { role: 'assistant', content: '' }]);

    try {
      const tid = await ensureThread();
      await sendMessageStream(tid, text, delta => {
        setMessages(prev => {
          const copy = [...prev];
          const last = copy[copy.length - 1];
          copy[copy.length - 1] = { ...last, content: last.content + delta };
          return copy;
        });
      });
    } catch (e) {
      console.error(e);
      setMessages(prev => [...prev, { role: 'system', content: `Error: ${(e as Error).message}` }]);
    } finally {
      setBusy(false);
    }
  }

  async function newConversation() {
    try {
      const tid = await createThread();
      localStorage.setItem(STORAGE_KEY, tid);
      setThreadId(tid);
      setMessages([]);
    } catch (e) {
      console.error(e);
      setMessages([{ role: 'system', content: `Error: ${(e as Error).message}` }]);
    }
  }

  return (
    <div className="app">
      <header>
        <h1>Microsoft Foundry Chat — POC</h1>
        <button onClick={newConversation} disabled={busy}>New chat</button>
      </header>
      <div ref={scrollRef} style={{ flex: 1, overflow: 'hidden', display: 'flex' }}>
        <ChatWindow messages={messages} />
      </div>
      <Composer disabled={busy} onSend={handleSend} />
    </div>
  );
}
