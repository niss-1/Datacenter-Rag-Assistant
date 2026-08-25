import { useState } from 'react'

export default function ChatInput({ onSend, disabled }) {
  const [text, setText] = useState('')

  function submit() {
    const value = text.trim()
    if (!value || disabled) return
    onSend(value)
    setText('')
  }

  function onKeyDown(e) {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault()
      submit()
    }
  }

  return (
    <div className="chat-input-bar">
      <div className="chat-input-wrap">
        <textarea
          rows={2}
          value={text}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={onKeyDown}
          placeholder="Datacenter hakkında bir soru sorun (Örn: Plesk ne işe yarar?)..."
          disabled={disabled}
        />
        <button className="btn btn-primary" onClick={submit} disabled={disabled || !text.trim()}>
          Gönder
        </button>
      </div>
    </div>
  )
}
