# TibaHomeTask - Search for GitHub Repositories web app

A home task to build microservices application structure for searching repositories on github site, managing favorites, and analyzing repository health metrics.

## Tradeoffs & Next Steps

## Project Overview

This application allows to only authenticated users to:
- Search repositories in real-time
- Save repositories to faverites page.
- Auto analyze repository health with a custom scoring.
- View detailed metrics and insights for favorites repos.

## Architecture

### Microservices Architecture
- **Auth Service** (Port 5001): JWT-based authentication
- **Search Service** (Port 5002): GitHub API integration with Redis caching
- **Favorites Service** (Port 5003): Favorites management with PostgreSQL
- **Analysis Worker**: Background job processing with RabbitMQ
- **API Gateway** (Port 5000): routing using Ocelot
- **Web Client** (Port 4200/8080): Angular using Material Design for easy development

### Technology Stack
- **Backend**: .NET 8 using Minimal APIs
- **Frontend**: Angular 20, TypeScript, Angular Material
- **Database**: PostgreSQL 17
- **Cache**: Redis
- **Message Queue**: RabbitMQ
- **Containerization**: Docker

## Prerequisites

- Docker Desktop installed and running
- Node.js 22 and npm (for local development)
- .NET 8 SDK (for local development)
- Git

## Quick Start

### 1. Clone the Repository
```bash
git clone https://github.com/[your-username]/TibaHomeTask.git
cd TibaHomeTask
