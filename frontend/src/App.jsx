import { useCallback, useEffect, useRef, useState } from 'react'
import Sidebar from './components/Sidebar.jsx'
import ModelStatus from './components/ModelStatus.jsx'
import ChatWindow from './components/ChatWindow.jsx'
import ChatInput from './components/ChatInput.jsx'
import { getDocuments, getOllamaStatus, streamChat } from './services/api.js'

const WELCOME = {
  id: 'welcome',
  role: 'assistant',
  content:
    '👋 Merhaba! Ben Datacenter ve Altyapı konusunda uzman teknik destek asistanıyım. Sorularınızı sorabilirsiniz.',
}

export default function App() {
  const [documents, setDocuments] = useState([])
  const [sources, setSources] = useState([])
  const [hasSearched, setHasSearched] = useState(false)
  const [messages, setMessages] = useState([WELCOME])
  const [status, setStatus] = useState(null)
  const [statusLoading, setStatusLoading] = useState(true)
  const [sending, setSending] = useState(false)
  const abortRef = useRef(null)
  const streamContentRef = useRef('')
  const noContextRef = useRef(false)

  const refreshDocuments = useCallback(async () => {
    try {
      const docs = await getDocuments()
      setDocuments(docs)
    } catch {
      /* backend henüz yoksa sessiz geç */
    }
  }, [])

  const refreshStatus = useCallback(async () => {
    setStatusLoading(true)
    try {
      const s = await getOllamaStatus()
      setStatus(s)
    } catch {
      setStatus({
        connected: false,
        model: '—',
        message: 'Ollama Offline',
      })
    } finally {
      setStatusLoading(false)
    }
  }, [])

  useEffect(() => {
    refreshDocuments()
    refreshStatus()
    const t = setInterval(refreshStatus, 15000)
    return () => {
      clearInterval(t)
      abortRef.current?.abort()
    }
  }, [refreshDocuments, refreshStatus])

  async function handleSend(question) {
    if (sending) return
    setSending(true)

    const userMsg = { id: crypto.randomUUID(), role: 'user', content: question }
    const assistantId = crypto.randomUUID()
    streamContentRef.current = ''
    noContextRef.current = false
    setMessages((prev) => [
      ...prev,
      userMsg,
      { id: assistantId, role: 'assistant', content: '', streaming: true },
    ])

    const controller = new AbortController()
    abortRef.current = controller

    try {
      await streamChat(
        question,
        (evt) => {
          if (evt.type === 'sources') {
            setHasSearched(true)
            setSources(Array.isArray(evt.data) ? evt.data : [])
          } else if (evt.type === 'no_context') {
            noContextRef.current = true
            setHasSearched(true)
            setSources([])
            const answer = evt.data?.answer || 'Bu bilgi yüklenen dokümanlarda bulunamadı.'
            streamContentRef.current = answer
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantId ? { ...m, content: answer, streaming: false } : m,
              ),
            )
          } else if (evt.type === 'token') {
            if (noContextRef.current) return
            const token = evt.data?.content ?? ''
            streamContentRef.current += token
            const snapshot = streamContentRef.current
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantId ? { ...m, content: snapshot, streaming: true } : m,
              ),
            )
          } else if (evt.type === 'error') {
            const msg = evt.data?.message || 'Bir hata oluştu.'
            streamContentRef.current = msg
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantId ? { ...m, content: msg, streaming: false } : m,
              ),
            )
          } else if (evt.type === 'done') {
            setMessages((prev) =>
              prev.map((m) =>
                m.id === assistantId
                  ? { ...m, content: streamContentRef.current, streaming: false }
                  : m,
              ),
            )
          }
        },
        controller.signal,
      )
    } catch (err) {
      if (err.name !== 'AbortError') {
        const msg =
          streamContentRef.current ||
          err.message ||
          "Local AI modeline bağlanılamadı. Lütfen Ollama'nın çalıştığından emin olun."
        setMessages((prev) =>
          prev.map((m) =>
            m.id === assistantId ? { ...m, content: msg, streaming: false } : m,
          ),
        )
      }
    } finally {
      setMessages((prev) =>
        prev.map((m) =>
          m.id === assistantId
            ? { ...m, content: streamContentRef.current || m.content, streaming: false }
            : m,
        ),
      )
      setSending(false)
      abortRef.current = null
    }
  }

  return (
    <div className="app-shell">
      <Sidebar
        documents={documents}
        sources={sources}
        hasSearched={hasSearched}
        onDocumentsChanged={refreshDocuments}
      />
      <main className="main">
        <header className="topbar">
          <ModelStatus status={status} loading={statusLoading} />
          <button className="btn btn-ghost" onClick={refreshStatus}>
            Yenile
          </button>
        </header>
        <ChatWindow messages={messages} />
        <ChatInput onSend={handleSend} disabled={sending} />
      </main>
    </div>
  )
}
