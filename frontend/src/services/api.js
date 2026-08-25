const API_BASE = import.meta.env.VITE_API_BASE || ''

async function parseError(res) {
  try {
    const data = await res.json()
    return data.message || data.title || 'Bir hata oluştu.'
  } catch {
    return 'Bir hata oluştu.'
  }
}

export async function getHealth() {
  const res = await fetch(`${API_BASE}/api/health`)
  if (!res.ok) throw new Error('Backend bağlantısı başarısız.')
  return res.json()
}

export async function getOllamaStatus() {
  const res = await fetch(`${API_BASE}/api/ollama/status`)
  if (!res.ok) throw new Error(await parseError(res))
  return res.json()
}

export async function getDocuments() {
  const res = await fetch(`${API_BASE}/api/documents`)
  if (!res.ok) throw new Error(await parseError(res))
  return res.json()
}

export async function uploadDocument(file, onStage) {
  onStage?.('Doküman işleniyor...')
  const form = new FormData()
  form.append('file', file)

  const stageTimer = setTimeout(() => onStage?.('Embedding oluşturuluyor...'), 800)
  const stageTimer2 = setTimeout(() => onStage?.('Indexleniyor...'), 2500)

  try {
    const res = await fetch(`${API_BASE}/api/documents/upload`, {
      method: 'POST',
      body: form,
    })
    clearTimeout(stageTimer)
    clearTimeout(stageTimer2)

    if (!res.ok) {
      throw new Error(await parseError(res))
    }
    return res.json()
  } catch (e) {
    clearTimeout(stageTimer)
    clearTimeout(stageTimer2)
    throw e
  }
}

export async function deleteDocument(id) {
  const res = await fetch(`${API_BASE}/api/documents/${id}`, { method: 'DELETE' })
  if (!res.ok) throw new Error(await parseError(res))
  return res.json()
}

export async function setDocumentActive(id, active) {
  const path = active ? 'activate' : 'deactivate'
  const res = await fetch(`${API_BASE}/api/documents/${id}/${path}`, { method: 'POST' })
  if (!res.ok) throw new Error(await parseError(res))
  return res.json()
}

/**
 * Streaming chat — NDJSON satırlarını callback ile iletir.
 * Stream tamamen bitene kadar okur; yarım JSON satırlarını buffer'da biriktirir.
 */
export async function streamChat(question, onEvent, signal) {
  const res = await fetch(`${API_BASE}/api/chat`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Accept: 'application/x-ndjson' },
    body: JSON.stringify({ question }),
    signal,
  })

  if (!res.ok) {
    throw new Error(await parseError(res))
  }

  if (!res.body) {
    throw new Error('Streaming desteklenmiyor (boş response body).')
  }

  const reader = res.body.getReader()
  const decoder = new TextDecoder()
  let buffer = ''
  let sawDone = false

  try {
    while (true) {
      const { done, value } = await reader.read()
      if (done) break

      buffer += decoder.decode(value, { stream: true })
      const lines = buffer.split('\n')
      buffer = lines.pop() || ''

      for (const line of lines) {
        if (!line.trim()) continue
        try {
          const evt = JSON.parse(line)
          if (evt.type === 'done') sawDone = true
          onEvent(evt)
        } catch {
          // Yarım/bozuk satır — bir sonraki chunk ile tamamlanabilir
        }
      }
    }

    buffer += decoder.decode()
    if (buffer.trim()) {
      try {
        const evt = JSON.parse(buffer)
        if (evt.type === 'done') sawDone = true
        onEvent(evt)
      } catch {
        /* ignore trailing garbage */
      }
    }

    if (!sawDone) {
      onEvent({ type: 'done', data: { incomplete: true } })
    }
  } finally {
    try {
      reader.releaseLock()
    } catch {
      /* already released */
    }
  }
}
