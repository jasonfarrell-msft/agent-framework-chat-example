import type { ChatMessage } from '../api/chatClient';

interface Props { messages: ChatMessage[]; }

export function ChatWindow({ messages }: Props) {
  return (
    <div className="messages">
      {messages.map((m, i) => (
        <div key={m.id ?? i} className={`bubble ${m.role}`}>
          {m.content}
        </div>
      ))}
    </div>
  );
}
