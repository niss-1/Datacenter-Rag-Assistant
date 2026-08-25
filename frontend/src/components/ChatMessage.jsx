export default function ChatMessage({ message }) {
  const isUser = message.role === 'user'

  return (
    <div className={`message ${isUser ? 'user' : 'assistant'}`}>
      <div className="role">{isUser ? 'SİZ' : 'ASİSTAN'}</div>
      <div>{message.content}</div>
      {message.streaming && !message.content && (
        <div className="typing" aria-label="yazıyor">
          <span />
          <span />
          <span />
        </div>
      )}
      {message.streaming && message.content && (
        <div className="typing" style={{ marginTop: 8 }}>
          <span />
          <span />
          <span />
        </div>
      )}
    </div>
  )
}
