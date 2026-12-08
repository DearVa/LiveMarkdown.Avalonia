# Mermaid Samples

This page collects representative Mermaid diagrams for the native renderer. Some diagram types are intentionally included before their Avalonia renderer is complete, so this file can work as a living implementation checklist.

## Flowchart

```mermaid
---
title: Native Flowchart
---
%%{init: {"theme": "base", "title": "Flowchart Init Title"}}%%
flowchart LR
    accTitle: Flowchart sample
    accDescr: A small flowchart with node shapes, edge labels, styles, and markdown labels.

    Source([Markdown source])
    Parse["`**Parse** markdown`"]
    Detect{Mermaid block?}
    Native[/Native renderer/]
    Markdown[Markdown blocks]
    Cache[(Diagram cache)]
    Compose[Compose visual tree]
    Done([Done])

    Source --> Parse --> Detect
    Detect -->|yes| Native --> Cache --> Compose
    Detect -->|no| Markdown --> Compose
    Compose --> Done

    classDef accent fill:#e8f3ff,stroke:#2f80ed,color:#123;
    classDef neutral fill:#f5f5f5,stroke:#777,color:#222;
    class Native,Cache accent
    class Markdown,Compose neutral
```

## State Diagram

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Loading : request
    Loading --> Ready : success
    Loading --> Error : failure
    Error --> Loading : retry
    Ready --> [*]

    classDef hot fill:#fff4cc,stroke:#c49000,color:#2f2400
    class Loading hot
```

## Sequence Diagram

```mermaid
sequenceDiagram
    actor User as User
    participant UI as LiveMarkdown UI
    participant Renderer as MermaidPresenter
    participant Parser as Mermaider

    User->>UI: Open mermaid.md
    UI->>Renderer: Set Text
    Renderer->>Parser: Preprocess and parse
    Parser-->>Renderer: Positioned diagram
    Renderer-->>UI: Draw to DrawingContext

    alt Parse succeeds
        UI-->>User: Native diagram
    else Parse fails
        UI-->>User: Error fallback
    end

    Note over Renderer,Parser: init/frontmatter/accessibility lines are stripped before parsing
```

## Class Diagram

```mermaid
classDiagram
    namespace LiveMarkdown {
        class MermaidPresenter {
            +Text string
            +NodeLabelFontSize double
            +Render(DrawingContext) void
        }

        class MermaidTextRenderer {
            <<internal>>
            +DrawInlineText() void
            +DrawTextWithBackground() void
        }

        class MermaidInlineTextParser {
            <<internal>>
            +ParseMarkdown() MermaidTextLayout
            +ParseMermaiderHtmlLike() MermaidTextLayout
        }
    }

    MermaidPresenter --> MermaidTextRenderer : uses
    MermaidTextRenderer --> MermaidInlineTextParser : parses labels
```

## ER Diagram

```mermaid
erDiagram
    CUSTOMER ||--o{ ORDER : places
    ORDER ||--|{ ORDER_ITEM : contains
    PRODUCT ||--o{ ORDER_ITEM : appears_in

    CUSTOMER {
        string id PK
        string name
        string email UK "contact email"
    }

    ORDER {
        string id PK
        date createdAt
        decimal total
    }

    ORDER_ITEM {
        string id PK
        int quantity
    }

    PRODUCT {
        string id PK
        string name
        decimal price
    }
```

## Pie Chart

```mermaid
pie showData
    title Renderer Work Split
    "Flowchart and State" : 35
    "Shared helpers" : 20
    "Sequence/Class/ER" : 25
    "Other charts" : 20
```

## Quadrant Chart

```mermaid
quadrantChart
    title Renderer Priorities
    x-axis Low complexity --> High complexity
    y-axis Low visual risk --> High visual risk
    quadrant-1 Polish later
    quadrant-2 Design carefully
    quadrant-3 Quick wins
    quadrant-4 Implement first

    Flowchart: [0.25, 0.35]
    Sequence: [0.55, 0.75]
    Class: [0.65, 0.70]
    ER: [0.60, 0.65]
    Pie: [0.30, 0.25]
```

## Timeline

```mermaid
timeline
    title Native Mermaid Renderer Roadmap
    section Foundation
    Step 1 : Preprocessing : Presenter state
    Step 2 : Styled font sizes : Shared text helpers
    section Renderers
    Step 3 : Sequence : Class : ER
    Step 4 : Pie : Quadrant : Timeline
    section Compatibility
    Step 5 : Theme directives : Automation metadata
```

## Git Graph

```mermaid
gitGraph
    commit id: "init"
    branch native-renderer order: 2
    checkout native-renderer
    commit id: "flowchart"
    commit id: "text" tag: "helpers"
    checkout main
    commit id: "docs"
    merge native-renderer id: "merge-native" tag: "demo"
```

## Radar Chart

```mermaid
radar-beta
    title Renderer Coverage
    axis flow["Flowchart"], state["State"], seq["Sequence"], cls["Class"], er["ER"], charts["Charts"]
    min 0
    max 100
    graticule polygon
    curve current["Current"]{90, 80, 15, 10, 10, 5}
    curve target["Target"]{100, 100, 90, 90, 85, 80}
```

## Treemap

```mermaid
treemap-beta
  "Mermaid Native Renderer"
    "Foundation"
      "Preprocessor": 20
      "Presenter state": 20
      "Styles": 15
    "Text"
      "Markdown parser": 12
      "HTML-like parser": 10
      "FormattedText": 8
    "Diagram Renderers"
      "Sequence": 15
      "Class": 12
      "ER": 10
```

## Venn Diagram

```mermaid
venn-beta
    set Markdig["Markdown"]: 100
    set Mermaider["Mermaid model"]: 100
    set Avalonia["DrawingContext"]: 100
    union Markdig, Mermaider["Preprocessed labels"]
    union Mermaider, Avalonia["Native layout"]
    union Markdig, Avalonia["FormattedText spans"]
```

## Gantt Chart

```mermaid
gantt
    title 项目排期
    dateFormat YYYY-MM-DD
    section 设计
    需求调研 :done, a1, 2026-01-01, 7d
    原型设计 :active, a2, after a1, 10d
    section 开发
    后端实现 :b1, after a2, 20d
    前端实现 :b2, after a2, 25d
```

## Mindmap

```mermaid
mindmap
  root((LiveMarkdown 架构))
    解析层
      (Markdig 扩展)
      {{Mermaider 0.19}}
    渲染引擎
      [Avalonia 原生]
      ))几何缓存((
    用户体验
      )缩放平移(
```

## XY Chart

```mermaid
xychart-beta
    title "季度性能与吞吐对比"
    x-axis [Q1, Q2, Q3, Q4]
    y-axis "吞吐量 (ops/s)" 0 --> 120
    bar [45, 68, 88, 112]
    line [38, 60, 82, 108]
```

## Kanban Board

```mermaid
kanban
  Backlog
    Requirement Review
    API Alignment
  In Progress
    Native Gantt Renderer
    CJK Layout Tuning
  Done
    Mermaider 0.19 Upgrade
```

## User Journey

```mermaid
journey
    title Documentation Authoring Journey
    section Authoring
    Open Markdown : 5 : Author
    Write Gantt Syntax : 4 : Author, Reviewer
    section Preview
    Pan and Zoom Details : 5 : Author
    Verify Dark Theme : 4 : Designer
```

## Requirement Diagram

```mermaid
requirementDiagram
    requirement latency_req {
        id: REQ-101
        text: First-frame layout and render under 16ms
        risk: high
        verifymethod: test
    }
    element native_engine {
        type: Avalonia Renderer
        docRef: MermaidPresenter.cs
    }
    native_engine - satisfies -> latency_req
```

## C4 Context

```mermaid
C4Context
    title System Context Diagram
    Person(user, "Reader", "Reads technical docs with live Mermaid diagrams")
    System_Boundary(app, "Desktop Client") {
        System(viewer, "LiveMarkdown", "Native Avalonia renderer")
        SystemDb(cache, "Geometry Cache", "Retained layout and paint cache")
    }
    System_Ext(cloud, "Remote Repo", "Syncs Markdown documents")
    Rel(user, viewer, "Interacts")
    BiRel(viewer, cache, "Reads/Writes")
    Rel(viewer, cloud, "Fetches", "HTTPS")
```

## Architecture Diagram

```mermaid
architecture-beta
    group edge(cloud)[Edge]
    group core(server)[Core Services]
    service gw(internet)[API Gateway] in edge
    service api(server)[Engine] in core
    service db(database)[Database] in core
    gw:R --> L:api
    api:R --> L:db
```

## Block Diagram

```mermaid
block-beta
    columns 3
    Frontend["Frontend"] Backend["Core Renderer"] Engine["Pipeline"]
    space
    Cache["Geometry & Paint Cache"]:2 Storage("Storage")
    Frontend -->|IPC| Backend
    Backend --> Storage
```

## Sankey Diagram

```mermaid
sankey-beta
    Budget,UI Experience,55
    Budget,Core Engine,85
    Budget,Testing,40
    Core Engine,Layout,45
    Core Engine,Caching,40
```

## Packet Diagram

```mermaid
packet-beta
    title Custom Frame Header
    0-15: "Src Port"
    16-31: "Dst Port"
    32-63: "Sequence Number"
    64-67: "Offset"
    68-73: "Flags"
    74-95: "Window & Checksum"
```

## Tree View

```mermaid
treeView-beta
    LiveMarkdown.Avalonia/ ## Repository root
        src/ ## Source code
            LiveMarkdown.Avalonia.Mermaid/ :::highlight
                Rendering/ ## 24 native diagram renderers
                MarkdownMermaid.cs icon(file:code) ## Markdown host control
        tests/ ## Automated tests
```
