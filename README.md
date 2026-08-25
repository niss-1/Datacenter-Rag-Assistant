Datacenter RAG AI Assistant

Tamamen **on-premises (yerel)** kaynaklarla çalışan, kurumsal veri merkezi ve sistem dokümanları üzerinden teknik destek sağlayan **Retrieval-Augmented Generation (RAG)** tabanlı yapay zeka asistanı.

Amaç:
PDF, DOCX ve TXT formatındaki sistem, ağ ve altyapı dokümanlarını indeksleyip, kullanıcı sorularına yalnızca retrieval (anlamsal arama) ile bulunan bağlam üzerinden doğrudan teknik yanıtlar üretmek. Harici bulut AI servisleri kullanılmaz; veri gizliliği ve güvenliği yerel katmanda korunur.

Teknolojiler:
Frontend: React + Vite + Tailwind CSS

Backend: ASP.NET Core (.NET 9) Web API

Yerel LLM: Ollama (qwen2.5:3b)

Embedding Modeli: Ollama (nomic-embed-text)

Veritabanı: SQLite & Entity Framework Core

Sistem Mimarisi:
Frontend (React :5173) -> HTTP / SSE Akışı -> Backend (.NET 9 :5080)

DocumentService: Doküman yükleme, parçalama (chunking) ve SQLite kaydı

RetrievalService: Soru embedding'i, kosinüs benzerliği ve filtreleme

RagChatService: Prompt derleme, Ollama streaming yanıt ve kaynak iletimi

OllamaService: Yerel modellerin yönetimi

RAG Akışı:
Doküman Yükleme -> Metin Çıkarma -> Chunking (550) -> Embedding -> SQLite İndeksleme
Kullanıcı Sorgusu -> Vektör Arama -> Kosinüs Benzerliği -> Top-4 Bağlam -> Ollama Stream Yanıt

Konfigürasyon (appsettings.json)
Ollama Model: qwen2.5:3b

Embedding Model: nomic-embed-text

Top-K: 4

Chunk Size: 550

Chunk Overlap: 80

Max Output Tokens: 350

Min Similarity: 0.65

Confident Similarity: 0.70

Kurulum ve Çalıştırma
Ollama Modellerini İndirin:
ollama pull qwen2.5:3b
ollama pull nomic-embed-text
ollama serve

Backend'i Başlatın:
cd backend
dotnet restore
dotnet run
(API servisi http://localhost:5080 üzerinde dinler)

Frontend'i Başlatın:
cd frontend
npm install
npm run dev
(Arayüz http://localhost:5173 üzerinde açılır)

API Uç Noktaları
GET /api/health : API sağlık kontrolü

GET /api/ollama/status : Model durumu

GET /api/documents : Yüklü doküman listesi

POST /api/documents/upload : Doküman yükleme ve indeksleme

DELETE /api/documents/{id} : Doküman silme

POST /api/chat : RAG tabanlı akış sohbet

Performans ve Güvenlik
Erken Kesme: Eşleşen bağlam yoksa LLM çağrılmadan hızlı yanıt verilir, halüsinasyon engellenir.

Model Warm-Up: Uygulama açılışında model RAM'de tutularak ilk yanıt gecikmesi önlenir.

Akış Desteği: Token bazlı SSE akışı ile anlık çıktı üretilir.

Güvenlik: Yalnızca izinli dosya formatları (.pdf, .docx, .txt) kabul edilir, SHA-256 ile mükerrer kontrolü yapılır.

