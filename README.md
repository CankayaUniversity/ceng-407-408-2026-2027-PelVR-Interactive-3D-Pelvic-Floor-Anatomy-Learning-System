<p align="center">
<img width="280" height="280" alt="PelVR Logo" src="https://github.com/user-attachments/assets/78a290e5-3b0a-4d26-807e-1bfcbd8db2cd" />

</p>

# PelVR

### Interactive 3D Pelvic Floor Anatomy Learning System

A virtual reality learning platform for nursing and midwifery students, combining interactive pelvic anatomy, guided learning, assessment, and a course-grounded AI assistant.

![Unity](https://img.shields.io/badge/Unity-6000.6.9f1-222222?style=for-the-badge&logo=unity&logoColor=white)
![Meta Quest](https://img.shields.io/badge/Meta%20Quest-VR-0467DF?style=for-the-badge&logo=meta&logoColor=white)
![Blender](https://img.shields.io/badge/Blender-3D%20Modelling-E87D0D?style=for-the-badge&logo=blender&logoColor=white)
![C#](https://img.shields.io/badge/C%23-Development-512BD4?style=for-the-badge)
![Python](https://img.shields.io/badge/Python-AI%20Backend-3776AB?style=for-the-badge&logo=python&logoColor=white)
![FastAPI](https://img.shields.io/badge/FastAPI-REST%20API-009688?style=for-the-badge&logo=fastapi&logoColor=white)
![OpenXR](https://img.shields.io/badge/OpenXR-VR%20Runtime-5468FF?style=for-the-badge)
![RAG](https://img.shields.io/badge/RAG-AI%20Assistant-6941C6?style=for-the-badge)

**Senior Capstone Project · Çankaya University · CENG 407–408 · 2026–2027**

[Project Wiki](https://github.com/CankayaUniversity/ceng-407-408-2026-2027-PelVR-Interactive-3D-Pelvic-Floor-Anatomy-Learning-System/wiki) · [Issues](https://github.com/CankayaUniversity/ceng-407-408-2026-2027-PelVR-Interactive-3D-Pelvic-Floor-Anatomy-Learning-System/issues)



## 📌 Overview

**PelVR** is an educational Virtual Reality application designed to help nursing and midwifery students explore the anatomy of the female pelvis and pelvic floor in three dimensions.

Set in a virtual hospital environment, the application allows students to examine layered anatomical models, identify individual structures, read anatomical information, and practise applying their knowledge through interactive learning activities and assessments.

The educational scope is based on maternal anatomy and childbirth-related course materials from Escola Superior de Enfermagem do Porto (ESEP). An AI assistant based on Retrieval-Augmented Generation (RAG) is being developed to provide additional learning support using selected course content.

PelVR is being developed within the scope of CENG 407 and CENG 408 at Çankaya University.



## 🎯 Motivation

Pelvic floor anatomy is difficult to understand through two-dimensional illustrations. The pelvis contains bones, muscles, ligaments, joints, and organs with complex spatial relationships.

Traditional learning materials can make it difficult for students to:

- Identify structures from different anatomical viewpoints.
- Understand the relationship between the pelvic floor and the bony pelvis.
- Examine structures hidden beneath other anatomical layers.
- Understand anatomical relationships relevant to pregnancy and childbirth.
- Repeat interactive learning activities independently.

**PelVR aims to address these difficulties through an interactive, layered 3D learning environment that complements traditional anatomy education.**



## ✨ Key Features

### 🦴 Interactive Anatomy Explorer

The anatomy module allows students to:

- Rotate and examine the pelvic model from different viewpoints.
- Select and highlight individual anatomical structures.
- Explore specific anatomical regions and landmarks.
- Show or hide anatomical layers.
- Isolate structures and adjust model visibility.
- Access anatomical information cards.
- Switch between English, Turkish, Portuguese, and Latin terminology.

The region selection system distinguishes whole bones, anatomical regions, and detailed landmarks.

The full anatomical model package contains 85 meshes across five anatomical layers.



### 🏥 Virtual Hospital Environment

PelVR organises the learning experience around four main areas.

| **Area** | **Purpose** |
| --- | --- |
| Lobby | Entry point and navigation between learning areas |
| Anatomy Lab | Interactive anatomical exploration and guided learning |
| Treatment Room | Childbirth-related educational scenarios and demonstrations |
| Assessment Room | Anatomy identification tasks, quizzes, and feedback |

The virtual hospital provides a consistent environment for exploration, learning, and assessment.



### 📖 Guided Learning

The guided learning module is designed to help students progress through selected topics in pelvic and pelvic floor anatomy.

Learning activities focus on:

- Identifying anatomical structures.
- Understanding anatomical functions.
- Exploring anatomical layers.
- Recognising pelvic landmarks.
- Understanding pelvic measurements.
- Relating anatomical knowledge to pregnancy and childbirth.



### 🧪 Assessment

The assessment module is designed to reinforce learning through interactive tasks and feedback.

The planned assessment functionality includes:

- Anatomy identification directly on the 3D model.
- Knowledge-based questions.
- Interactive anatomical exercises.
- Immediate feedback.
- Score and performance tracking.



### 🤖 AI Learning Assistant

PelVR incorporates a RAG-based AI learning assistant designed to answer anatomy-related questions using selected educational materials.

The AI assistant is designed to support:

- Anatomy-focused question answering.
- Course-grounded explanations.
- Contextual learning assistance.
- Speech-based interaction.
- Text and spoken responses.

An initial RAG prototype and a separate voice interaction prototype have been developed. Full integration and evaluation remain part of the ongoing development process.



## 🧩 Anatomical Model

The anatomical model is organised into five layers to support individual structure selection and layered exploration.

| **Anatomical Layer** | **Mesh Count** |
| --- | ---: |
| Bones | 7 |
| Muscles | 17 |
| Ligaments | 41 |
| Connective Tissue | 7 |
| Joint-Related Structures | 13 |
| **Total** | **85** |

Left and right anatomical meshes are counted separately where applicable.

### Bone Anatomy

The bony pelvis model includes:

- Left and right hip bones
- Sacrum and coccyx
- L4 and L5 vertebrae
- Proximal portions of the left and right femurs

The bone region system contains 66 atomic anatomical regions and supports multiple levels of selection:

1. Whole Bone
2. Anatomical Region
3. Anatomical Detail

Further development will expand anatomical content, modular interactions, reproductive organ integration, and childbirth-related anatomical demonstrations.



## 🏗️ System Architecture

PelVR separates the Unity VR application from the AI backend. Core anatomy exploration and learning activities are designed to remain available without a network connection, while AI functionality requires access to the backend service.

```mermaid
flowchart TD
    U[Student] --> VR[Unity VR Application]
    VR --> XR[OpenXR and XR Interaction Toolkit]
    VR --> H[Virtual Hospital]

    H --> L[Lobby]
    H --> A[Anatomy Lab]
    H --> T[Treatment Room]
    H --> Q[Assessment Room]

    VR --> D[Local Anatomy and Learning Data]
    VR <-->|HTTP / JSON| API[FastAPI AI Service]

    API --> R[RAG Retrieval]
    R --> E[Selected ESEP Course Materials]
    R --> M[Language Model]
    M --> API
```

The diagram represents the intended system architecture. End-to-end AI integration and standalone deployment remain under development.



## 🧠 AI Pipeline

The initial AI prototype uses selected educational content and a locally hosted Qwen model through Ollama.

```mermaid
flowchart TD
    A[Student Question]
    A --> B[Retrieve Relevant Course Content]
    B --> C[Construct Context and Prompt]
    C --> D[Language Model]
    D --> E[Generate Anatomy-Focused Answer]
    E --> F[Return Response to Unity]
    F --> G[Text or Voice Output]
```

The RAG approach is intended to ground AI-generated answers in selected educational resources.

The documented API design includes a `POST /ask` endpoint for anatomy-related questions.



## 🛠️ Tech Stack

### VR Application

| **Technology** | **Purpose** |
| --- | --- |
| Unity 6000.6.9f1 | Main VR development environment |
| C# | Application logic, UI, and interaction systems |
| XR Interaction Toolkit | VR controller interaction and locomotion |
| OpenXR | VR device support |
| Meta Quest | Target VR headset platform |
| Universal Render Pipeline (URP) | Rendering |
| Blender | Anatomical modelling, segmentation, rigging, and animation |

### AI Backend

| **Technology** | **Purpose** |
| --- | --- |
| Python | AI backend development |
| FastAPI | REST API and Unity communication |
| RAG | Course-grounded response generation |
| Qwen | Language model used in the initial prototype |
| Ollama | Local language model hosting |
| JSON | Structured educational and anatomical data |

### Development Tools

| **Technology** | **Purpose** |
| --- | --- |
| Git | Version control |
| GitHub | Collaborative software development |
| GitHub Issues | Task and issue tracking |
| GitHub Wiki | Academic and technical documentation |



## 🖼️ Screenshots

Screenshots of the PelVR prototype will be added as development progresses.

<!--
| **Lobby** | **Anatomy Lab** |
| --- | --- |
| ![Lobby](docs/images/lobby.png) | ![Anatomy Lab](docs/images/anatomy-lab.png) |

| **Treatment Room** | **Assessment Room** |
| --- | --- |
| ![Treatment Room](docs/images/treatment-room.png) | ![Assessment Room](docs/images/assessment-room.png) |

| **Anatomy Explorer** | **AI Assistant** |
| --- | --- |
| ![Anatomy Explorer](docs/images/anatomy-explorer.png) | ![AI Assistant](docs/images/ai-assistant.png) |
-->



## 🚀 Getting Started

### Prerequisites

- Git
- Unity Hub
- Unity 6000.6.9f1
- Meta Quest headset
- Meta Quest Link
- Android Build Support for standalone development
- Android SDK, NDK, and OpenJDK
- Python and the required dependencies for AI development

### Unity Setup

1. Clone the repository:

   ```bash
   git clone https://github.com/CankayaUniversity/ceng-407-408-2026-2027-PelVR-Interactive-3D-Pelvic-Floor-Anatomy-Learning-System.git
   ```

2. Open Unity Hub and add the `PelVR` Unity project folder.

3. Open the project using Unity 6000.6.9f1.

4. Allow Unity to resolve the required packages.

5. Import the team-distributed anatomical model packages and required environment assets that are not included in the repository.

6. Open the entry scene:

   ```text
   Assets/PelVR/Scenes/Lobby.unity
   ```

7. Connect the Meta Quest headset through Quest Link.

8. Confirm that OpenXR is enabled in the project settings.

9. Enter Play Mode.

> The prototype has been tested using Meta Quest Link and Unity Play Mode. Standalone Android APK validation remains part of the upcoming development work.



### AI Backend Setup

The AI backend is developed separately from the Unity application.

Detailed backend installation instructions, dependency configurations, model requirements, and service launch commands will be documented following complete system integration.

Private credentials and API keys must not be committed to version control.



## 📚 Educational Scope

PelVR focuses on pelvic and pelvic floor anatomy relevant to nursing and midwifery education.

### Anatomical Topics

- Pelvic bones and anatomical landmarks
- Pelvic joints and ligaments
- Pelvic floor muscles
- Connective tissue
- Pelvic types
- Pelvic anatomical diameters
- Spatial relationships between anatomical structures
- Maternal anatomical changes during pregnancy and childbirth

### Educational Resources

The educational content is based on selected course materials from Escola Superior de Enfermagem do Porto (ESEP):

- *Anatomofisiologia do trabalho de parto — Parte I: Anatomia materna*
- *Anatomofisiologia do trabalho de parto — Parte IV: Processos maternos*



## 🧪 Testing & Evaluation

The project evaluation process includes:

- Unity Editor validation
- Anatomical model validation
- VR interaction testing
- Meta Quest headset testing
- Usability evaluation
- Assessment performance analysis
- AI response quality evaluation
- Anatomical accuracy and educational content review
- VR performance and comfort evaluation

The standalone application targets a frame rate of at least 72 FPS.

Formal performance measurements and educational effectiveness evaluation will be conducted in subsequent development stages.



## 📍 Development Status

### CENG 407 — Prototype Development

- Virtual hospital environment
- Room navigation and XR infrastructure
- Interactive pelvic anatomy model
- Anatomical region selection
- Multilingual anatomical terminology
- Anatomical information cards
- Unity Editor model validation
- Meta Quest Link testing
- Initial learning and assessment components
- Initial AI and voice interaction prototypes

### CENG 408 — Planned Development

- Expanded anatomical model and interactions
- Reproductive organ integration
- Childbirth-related scenarios and animations
- Extended guided learning and assessment activities
- AI assistant integration
- Standalone Meta Quest deployment
- Performance optimisation
- Expert validation
- User testing and educational evaluation



## 📄 Project Documentation

Academic and technical documentation is maintained in the project wiki.

- [Project Wiki](https://github.com/CankayaUniversity/ceng-407-408-2026-2027-PelVR-Interactive-3D-Pelvic-Floor-Anatomy-Learning-System/wiki)

The documentation includes:

- Literature & Technology Review
- Product Vision & Scope
- System Architecture & Design Decisions
- Project Work Plan
- Project Reports
- Implementation Details
- Testing & Validation



## 👩‍💻 Team

| **Team Member** | **Main Responsibilities** |
| --- | --- |
| Burcu Selin Alkan | Anatomical research, 3D modelling, rigging, animation, and anatomy-specific XR interactions |
| Berra Aslan | Educational content, learning activities, assessments, and user interfaces |
| Beren Eker | Virtual hospital environment, XR infrastructure, application development, and system integration |
| Aybige Ardıç | AI/RAG system, educational data preparation, backend, and API development |



## 👩‍🏫 Advisor

**Assoc. Prof. Dr. Gül TOKDEMİR**



## 🎓 Acknowledgements

PelVR is being developed as a senior capstone project at **Çankaya University, Department of Computer Engineering**, within the scope of CENG 407 and CENG 408 during the 2026–2027 academic year.

We acknowledge the educational materials provided by Escola Superior de Enfermagem do Porto (ESEP) and the guidance and feedback of our academic advisor throughout the development process.



## ⚠️ Disclaimer

PelVR is an educational prototype intended to support anatomy learning.

It is not intended for medical diagnosis, medical treatment, surgical training, or professional clinical decision-making.



## 📄 License & Third-Party Assets

The project uses anatomical models and third-party assets that may be subject to their own licensing and attribution requirements.

Refer to the relevant asset attribution documentation and source licenses before redistributing any anatomical models or other materials.

Larger or restricted assets are distributed separately where required.



<p align="center">
  <b>PelVR</b><br>
  Çankaya University · Computer Engineering<br>
  2026–2027
