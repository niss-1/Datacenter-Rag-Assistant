import DocumentList from './DocumentList.jsx'
import SourcePanel from './SourcePanel.jsx'

export default function Sidebar({ documents, sources, hasSearched, onDocumentsChanged }) {
  return (
    <aside className="sidebar">
      <div className="brand">
        <h1>DATACENTER RAG</h1>
        <span>Local AI Assistant · Ollama</span>
      </div>
      <DocumentList documents={documents} onChanged={onDocumentsChanged} />
      <SourcePanel sources={sources} hasSearched={hasSearched} />
    </aside>
  )
}
