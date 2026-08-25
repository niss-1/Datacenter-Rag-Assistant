import { useState } from 'react'

export default function SourcePanel({ sources, hasSearched }) {
  const [selected, setSelected] = useState(null)

  if (!hasSearched) {
    return (
      <div className="panel sources-panel">
        <h2>SON YANIT KAYNAKLARI (CONTEXT)</h2>
        <p className="muted">Henüz bir arama yapılmadı.</p>
      </div>
    )
  }

  if (!sources || sources.length === 0) {
    return (
      <div className="panel sources-panel">
        <h2>SON YANIT KAYNAKLARI (CONTEXT)</h2>
        <p className="muted">İlgili kaynak bulunamadı.</p>
      </div>
    )
  }

  return (
    <div className="panel sources-panel">
      <h2>SON YANIT KAYNAKLARI (CONTEXT)</h2>
      <ul className="source-list">
        {sources.map((s) => (
          <li
            key={s.chunkId}
            className={`source-item ${selected?.chunkId === s.chunkId ? 'active' : ''}`}
            onClick={() => setSelected(s)}
            role="button"
            tabIndex={0}
            onKeyDown={(e) => e.key === 'Enter' && setSelected(s)}
          >
            <div className="doc-meta">
              <div className="doc-name">📄 {s.documentName}</div>
              <div className="similarity">Similarity: {Number(s.similarity).toFixed(2)}</div>
            </div>
          </li>
        ))}
      </ul>
      {selected && (
        <div className="source-detail">
          <strong>{selected.documentName}</strong>
          <div className="similarity">Similarity: {Number(selected.similarity).toFixed(2)}</div>
          <div style={{ marginTop: 6 }}>{selected.content}</div>
        </div>
      )}
    </div>
  )
}
