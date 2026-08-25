export default function ModelStatus({ status, loading }) {
  const online = status?.connected
  const modelLabel = status?.model || '—'

  return (
    <div className="model-status">
      <div className={`status-dot ${online ? 'online' : ''}`} />
      <div>
        <div className="model-title">
          {loading ? 'Kontrol ediliyor…' : modelLabel}
        </div>
        <div className="model-sub">
          {loading
            ? 'Ollama durumu alınıyor'
            : online
              ? `🟢 ${status.message || 'Ollama Connected'}`
              : `🔴 ${status?.message || 'Ollama Offline'}`}
        </div>
      </div>
    </div>
  )
}
