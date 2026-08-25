import { useRef, useState } from 'react'
import { deleteDocument, setDocumentActive, uploadDocument } from '../services/api.js'

export default function DocumentList({ documents, onChanged }) {
  const inputRef = useRef(null)
  const [status, setStatus] = useState('')
  const [busy, setBusy] = useState(false)

  async function handleUpload(e) {
    const file = e.target.files?.[0]
    e.target.value = ''
    if (!file) return

    setBusy(true)
    setStatus('Doküman işleniyor...')
    try {
      await uploadDocument(file, setStatus)
      setStatus('Doküman başarıyla eklendi.')
      await onChanged()
    } catch (err) {
      setStatus(err.message || 'Bu doküman işlenemedi.')
    } finally {
      setBusy(false)
    }
  }

  async function handleDelete(id) {
    if (!confirm('Doküman silinsin mi?')) return
    setBusy(true)
    try {
      await deleteDocument(id)
      await onChanged()
    } catch (err) {
      setStatus(err.message)
    } finally {
      setBusy(false)
    }
  }

  async function toggleActive(doc) {
    setBusy(true)
    try {
      await setDocumentActive(doc.id, !doc.isActive)
      await onChanged()
    } catch (err) {
      setStatus(err.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="panel docs-panel">
      <h2>AKTİF DOKÜMANLAR</h2>
      <div className="upload-row">
        <input
          ref={inputRef}
          type="file"
          accept=".pdf,.docx,.txt,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document,text/plain"
          hidden
          onChange={handleUpload}
        />
        <button className="btn btn-ghost" disabled={busy} onClick={() => inputRef.current?.click()}>
          + Doküman Yükle
        </button>
        <div className={`status-banner ${status.includes('başarı') ? 'ok' : status && !busy ? 'error' : ''}`}>
          {status}
        </div>
      </div>

      {documents.length === 0 ? (
        <p className="muted">Henüz doküman yok. PDF, DOCX veya TXT yükleyin.</p>
      ) : (
        <ul className="doc-list">
          {documents.map((d) => (
            <li key={d.id} className={`doc-item ${d.isActive ? '' : 'inactive'}`}>
              <div className="doc-meta">
                <div className="doc-name" title={d.fileName}>
                  📄 {d.fileName}
                </div>
                <div className="doc-sub">
                  {d.chunkCount} chunk · {d.isActive ? 'aktif' : 'pasif'}
                </div>
              </div>
              <div className="doc-actions">
                <button
                  className="icon-btn"
                  title={d.isActive ? 'Pasifleştir' : 'Aktifleştir'}
                  onClick={() => toggleActive(d)}
                  disabled={busy}
                >
                  {d.isActive ? '👁' : '👁‍🗨'}
                </button>
                <button className="icon-btn" title="Sil" onClick={() => handleDelete(d.id)} disabled={busy}>
                  ✕
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
