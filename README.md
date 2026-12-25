# Rakushu API

## Backend Platform & Business Logic Service

Rakushu API is the core backend service behind the Rakushu Japanese-learning platform. It orchestrates the end-to-end **video upload & processing pipeline** for publishing learning videos, powers **Spaced Repetition System (SRS)** and **Shadowing** practice, and manages supporting workflows including **Payment & Subscriptions**, **Issue Reporting & Curation**, and **Learning Tracking**.

> **Positioning:** `Rakushu.Api` serves REST APIs and realtime SignalR hubs for the Rakushu Platform frontend, while `Rakushu.Worker` handles asynchronous media, NLP, SRS, shadowing, and payment background jobs.

---

## 1. Project Overview

### 1.1 Project Name

| Item | Description |
| --- | --- |
| **Short name** | **Rakushu API** |
| **Full name** | **Rakushu — Backend Platform API & Background Worker** |
| **Primary purpose** | Video upload/processing pipeline, SRS, Shadowing, Payments, Reporting & Learning Tracking |
| **Runtime & framework** | .NET 8 / ASP.NET Core Minimal APIs + SignalR (`ShadowingSessionHub`) |
| **Architecture** | Clean Architecture + CQRS (`MediatR` + `FluentValidation`) |
| **Database** | PostgreSQL with `pgvector` (EF Core 8 + Dapper) |
| **Background processing** | `Rakushu.Worker` (`Microsoft.Extensions.Hosting`) |
| **Cloud & AI services** | AWS (S3, Bedrock, MediaConvert, Rekognition, Transcribe, Translate, SES) & Azure Cognitive Services Speech |

### 1.2 Short Description

Rakushu API exposes the REST API, realtime SignalR hub, and background worker fleet that drive the Rakushu learning platform.

It ingests Japanese videos from direct S3 multipart uploads or YouTube URLs, runs them through moderation, transcription, translation, NLP, knowledge matching, and embedding workers so they can be published to the platform for learners to watch. Once learners engage with content, it powers active recall through SM-2 SRS quizzes and flashcards, evaluates speaking fluency through solo/group shadowing sessions, and handles subscriptions, payments, issue reporting, and learning analytics.

---

## 2. Core Features

The platform is built around **three core features** backed by dedicated API modules and background workers.

### Core Feature 01 — Video Upload & Processing Pipeline → Platform Publishing

Turns raw uploaded or imported Japanese videos into curated, structured learning videos ready to watch on the platform.

```text
S3 Multipart Upload / YouTube URL
               |
               v
       VideoImportWorker
               |
               v
     VideoModerationWorker  (AWS Rekognition)
               |
               v
  ImportTranscriptWorker -> TranslateTranscriptWorker
               |
               v
   NlpProcessWorker / KnowledgeNlpProcessWorker  (Rakushu.Worker)
               |
               v
  KnowledgeMatchingWorker -> KnowledgeEmbeddingWorker  (pgvector)
               |
               v
     VideoReviewingWorker -> ChangeVideoStatus
               |
               v
   Published Video (Curated / My Videos + Learning Units + Transcripts)
```

Key capabilities include:

- **S3 Multipart Video Upload**: `CreateVideoMultipartUpload`, `CreateVideoPresignedPartUrl`, `CompleteVideoMultipartUpload`, `AbortVideoMultipartUpload`
- Presigned upload URLs for audio and image assets (`CreateAudioPresignedUrl`, `CreateImagePresignedUrl`)
- Personal (`My Videos`) and Curated video lifecycle management (`CreateVideo`, `UpdateVideo`, `DeleteVideo`, `ChangeVideoStatus`)
- Asynchronous media ingestion, moderation, transcript import/translation, NLP, knowledge matching, and embedding via `Rakushu.Worker` and **AWS MediaConvert**
- Processing job status and audit logs (`ProcessingJobLogs`)
- Presigned S3 playback URL generation for watching published videos, series, transcripts, and learning units

### Core Feature 02 — Spaced Repetition System (SRS)

Converts vocabulary encountered while watching videos into scheduled active recall practice using SM-2.

Key capabilities include:

- Saved vocabulary items and personal collections with `SrsSchedule` tracking
- **Dynamic Quiz Ordering**: prioritizes items using `PriorityScore = UrgencyScore - ImmersionBonusScore` (overdue days weighted upward; recent 7-day video encounters capped and weighted downward)
- Adaptive question selection based on repetition stage and listening exposure
- **Flashcard Sessions**: self-graded review with `FlashcardRating` (`Forgot = 1`, `Hard = 3`, `Easy = 5`)
- Background adaptive AI feedback on quiz attempts (`QuizEvaluationWorker`)
- Automatic cleanup of stale review sessions (`StaleQuizAttemptCleanupWorker`, `StaleFlashcardSessionCleanupWorker`)

### Core Feature 03 — Shadowing Practice & Pronunciation Assessment

Enables learners to practice speaking against authentic Japanese dialogue lines with automated scoring and realtime collaboration.

Key capabilities include:

- Shadowing materials, speakers, roles, and role lines management
- Solo & group shadowing sessions with invitations and member management (`ShadowingSessions`, `ShadowingSessionInvitations`, `ShadowingSessionMembers`)
- Realtime session updates via **SignalR** (`ShadowingSessionHub`)
- Automated audio normalization and pronunciation scoring powered by **Azure Cognitive Services Speech** and **FFMpegCore**
- Background workers: `ShadowingMaterialProcessingWorker`, `ShadowingAudioNormalizationWorker`, `ShadowingAssessmentWorker`, `ShadowingSessionCompletionWorker`, `ShadowingSessionExpirationWorker`
- Manual **Curator Reevaluation** workflow for disputed shadowing assessments

---

## 3. Supporting Features

Seven supporting domains ensure platform sustainability, content quality, security, personalized learning, and in-context AI assistance.

### Supporting Feature 01 — Payment & Subscriptions

- Subscription plans, features, and learner entitlements
- Runtime quota enforcement via `ISubscriptionUsageGuard`
- Payment and transaction processing with IPN webhook handling (`Endpoints/Webhook/`)
- Automated expiry and tracking workers: `PaymentExpiryWorker`, `TransactionExpiryWorker`, `SubscriptionTrackingWorker`

### Supporting Feature 02 — Report & Curation

- Learner issue reporting across `BankQuestion`, `TranscriptSegment`, `LearningUnit`, and `ShadowingAttempt`
- Curator triage workflow (`Pending` → `InReview` → `Resolved` / `Dismissed`)
- **Two-way resolve/dismiss validation**:
  - Reports whose targets were updated (or shadowing attempts with a `CuratorReevaluation`) cannot be dismissed and must be resolved
  - `ShadowingAttempt` reports without a `CuratorReevaluation` cannot be resolved until reevaluated
- OOV (Out-Of-Vocabulary) candidate review and knowledge graph curation

### Supporting Feature 03 — Learning Tracking & Recommendations

- Watch heartbeats, playback progress, completion detection, and watch history
- Passive vocabulary encounter tracking across videos
- **4-mode Krashen i+1 video recommendations**: `Discovery`, `Interest`, `Hybrid`, and `Ability` (with `excludeVideoId` and `excludeSeriesId` support for Watch Page)
- Learner progress and platform analytics (`Endpoints/Analytics/`)

### Supporting Feature 04 — AI Assistant (Watch Page Q&A)

- Allows learners to ask questions directly while watching videos for context-aware explanations of Japanese vocabulary, grammar, and dialogue
- Powered by **AWS Bedrock Runtime** and semantic context retrieved via **PostgreSQL `pgvector`** embeddings
- Managed through `AssistantEndpoints` and `AdminAssistantEndpoints` with subscription quota enforcement (`ISubscriptionUsageGuard`)

### Supporting Feature 05 — Authentication, User Profile & RBAC

- JWT Bearer authentication (including query-string token support for the SignalR `ShadowingSessionHub`)
- Registration, sign-in, token refresh, and password reset expiry cleanup (`PasswordResetCodeExpiryWorker`)
- Role-based access control (**Learner / Curator / Admin**)
- User profile and **learning interests** management, feeding directly into the Krashen i+1 recommendation engine

### Supporting Feature 06 — Japanese Knowledge Graph & Question Bank

- Structured linguistic knowledge (`KnowledgeUnit`, `KnowledgeMeaning`, `DependencyRelationship`, JLPT levels)
- Vector embeddings powered by `KnowledgeEmbeddingWorker` and **PostgreSQL `pgvector`**
- Question bank management (`BankQuestion`) for adaptive SRS Quiz generation

### Supporting Feature 07 — Runtime System Configuration & Admin Management

- Dynamic runtime configuration management (`Endpoints/Configuration/`) without requiring redeployment
- Administrative controls for AI assistant (`AdminAssistantEndpoints`) and operational/learning analytics (`Endpoints/Analytics/`)

---

## 4. Applied Methods & Technologies

| Layer / Domain | Technology |
| --- | --- |
| **Runtime & Web API** | .NET 8, ASP.NET Core Minimal APIs, `Asp.Versioning`, Swashbuckle (OpenAPI / Swagger) |
| **Realtime** | ASP.NET Core SignalR (`ShadowingSessionHub`) |
| **Architecture & CQRS** | Clean Architecture, `MediatR` 14.x, `FluentValidation` 12.x |
| **Data Access** | Entity Framework Core 8, `Npgsql.EntityFrameworkCore.PostgreSQL`, `Pgvector.EntityFrameworkCore`, `EFCore.NamingConventions`, `Dapper` |
| **Background Worker** | `Microsoft.Extensions.Hosting` (`Rakushu.Worker`) |
| **Cloud & AI (AWS)** | `AWSSDK.S3`, `AWSSDK.BedrockRuntime`, `AWSSDK.MediaConvert`, `AWSSDK.Rekognition`, `AWSSDK.TranscribeService`, `AWSSDK.Translate`, `AWSSDK.SimpleEmail`, `AWSSDK.CostExplorer` |
| **Speech & Media** | `Microsoft.CognitiveServices.Speech`, `FFMpegCore`, `YoutubeDLSharp`, `VideoLibrary` |
| **Security** | `Microsoft.AspNetCore.Authentication.JwtBearer` |
| **Testing** | Unit tests (`Rakushu.UnitTest`) & Integration tests (`Rakushu.IntegrationTest`) |
| **Local Environment** | Docker Compose (`src/Rakushu Docker Compose/docker-compose.yml`) |

---

## 5. System Architecture

Rakushu API follows **Clean Architecture** with strict dependency direction toward the Domain layer:

```text
+--------------------+      +--------------------+
|    Rakushu.Api     |      |   Rakushu.Worker   |
| (Minimal APIs +    |      | (Background Jobs)  |
|  SignalR Hub)      |      +---------+----------+
+---------+----------+                |
          |                           |
          +-------------+-------------+
                        |
                        v
            +-----------------------+
            |  Rakushu.Application  |
            |  (CQRS / Use Cases)   |
            +-----------+-----------+
                        |
        +---------------+---------------+
        |                               |
        v                               v
+-------------------+       +------------------------+
|  Rakushu.Domain   |       | Rakushu.Infrastructure |
| (Entities/Rules)  |       | (AWS, Azure, Auth, IO) |
+-------------------+       +-----------+------------+
                                        |
                                        v
                            +------------------------+
                            |  Rakushu.Persistence   |
                            | (EF Core, Dapper, PG)  |
                            +------------------------+
```

---

## 6. API Modules & Background Workers Overview

### API Modules (`src/Rakushu.Api/Endpoints/`)

| Module | Responsibility |
| --- | --- |
| `Material` | Videos, series, categories, transcripts, and learning units |
| `Storage` | S3 multipart video upload and presigned audio/image URLs |
| `Processing` | Pipeline job status and processing logs |
| `Learning` | SRS (saved items, flashcards, quizzes, history) & watch/recommendation tracking |
| `Shadowing` | Shadowing materials, roles, sessions, attempts, and curator reevaluations |
| `Subscription` | Plans, features, entitlements, payments, transactions, and usage quotas |
| `Webhook` | Payment IPN and external webhook callbacks |
| `Curation` | Learner issue reporting, curator triage, and OOV review |
| `Knowledge` | Knowledge units, meanings, and dependency relationships |
| `Analytics` | Learner progress and platform analytics |
| `Assistant` | AI learning assistant endpoints (AWS Bedrock) |
| `Authentication` | Sign-in, sign-up, token refresh, and password reset |
| `Configuration` | Runtime system configuration |
| `User` | User profiles, preferences, and interests |

### Background Workers (`src/Rakushu.Worker/`)

| Category | Workers |
| --- | --- |
| **Video & Knowledge Pipeline** | `VideoImportWorker`, `VideoModerationWorker`, `ImportTranscriptWorker`, `TranslateTranscriptWorker`, `NlpProcessWorker`, `KnowledgeNlpProcessWorker`, `KnowledgeMatchingWorker`, `KnowledgeEmbeddingWorker`, `VideoReviewingWorker` |
| **SRS** | `QuizEvaluationWorker`, `StaleQuizAttemptCleanupWorker`, `StaleFlashcardSessionCleanupWorker` |
| **Shadowing** | `ShadowingMaterialProcessingWorker`, `ShadowingAudioNormalizationWorker`, `ShadowingAssessmentWorker`, `ShadowingSessionCompletionWorker`, `ShadowingSessionExpirationWorker` |
| **Payment & Auth** | `PaymentExpiryWorker`, `TransactionExpiryWorker`, `SubscriptionTrackingWorker`, `PasswordResetCodeExpiryWorker` |

---

## 7. Getting Started & Local Development

### Prerequisites

- **.NET 8 SDK**
- **PostgreSQL 16+** with the **`pgvector`** extension enabled
- **Docker & Docker Compose** (optional, for running local infrastructure)

### Build, Run & Test

```bash
# Restore and build the entire solution
dotnet build Rakushu.slnx

# Run the Web API (includes SignalR Hub)
dotnet run --project src/Rakushu.Api

# Run the background worker (in a separate terminal)
dotnet run --project src/Rakushu.Worker

# Run unit and integration tests
dotnet test Rakushu.slnx
```

### Docker Compose

Local service orchestration files are located under `src/Rakushu Docker Compose/`:

- `docker-compose.yml` — container definitions
- `setup.md` — step-by-step local setup notes
- `.env` — local environment configuration (do not commit secrets or production credentials)

---

## 8. Repository Structure

```text
rakushu-api/
├── src/
│   ├── Rakushu.Api/              # ASP.NET Core Minimal APIs, SignalR Hub & Swagger host
│   ├── Rakushu.Application/      # CQRS commands, queries, validators & DTOs
│   ├── Rakushu.Domain/           # Domain entities, value objects, errors & rules
│   ├── Rakushu.Infrastructure/   # AWS, Azure Speech, FFmpeg, JWT & external clients
│   ├── Rakushu.Persistence/      # EF Core DbContext, configurations, repositories & Dapper
│   ├── Rakushu.Worker/           # Background hosted service workers
│   └── Rakushu Docker Compose/   # Local Docker Compose configuration & setup guide
├── tests/
│   ├── Rakushu.UnitTest/         # Unit test suite
│   └── Rakushu.IntegrationTest/  # Integration test suite
├── Directory.Build.props         # Shared MSBuild properties
└── Rakushu.slnx                  # Solution file
```

---

## 9. Contributors

| Contributor | Responsibility |
| --- | --- |
| **Trần Hoàng Hòa** | Backend / System Development |
| **Trần Hoàng Huy** | Backend / Engine / System Development |

---

## Architecture at a Glance

```text
                       RAKUSHU API
                            |
              +-------------+-------------+
              |                           |
              v                           v
         Rakushu.Api                Rakushu.Worker
      (REST API + SignalR)        (Background Jobs)
              |                           |
              +-------------+-------------+
                            |
    +---------+---------+---------+---------+
    |         |         |         |         |
  Video     SRS     Shadowing  Supporting  Pipeline
 Pipeline  (SM-2)   (SignalR   (Payment,   Workers
 & Watch            + Azure)   Report, Track)
    |         |         |         |         |
    +---------+---------+---------+---------+
                            |
                            v
                  PostgreSQL (pgvector)
                  + AWS / Azure Services
                            |
                            v
                Rakushu Learning Platform
```

<p align="center">
  <b>Rakushu API</b><br>
  Backend Platform &amp; Business Logic Service
</p>
