# 🚀 BackPilot

**BackPilot** is a modern, cron-based automated backup system built with .NET 9. It securely backs up files to MinIO (S3-compatible) storage, encrypts connection details, and sends real-time notifications via Telegram bot.

> 🔐 Encrypted database connection strings and real-time alerts ensure both security and observability.

---

## 📌 Features

- ⏰ Dynamic scheduling via cron expressions
- ☁️ Uploads compressed backups to MinIO (S3-compatible)
- 🔐 AES-256 encryption for sensitive connection strings
- 🤖 Telegram bot notifications for backup status
- 🗃️ Zips source directories before backup
- 📊 Backup logging and monitoring

---

## 🛠️ Requirements

- [.NET 9 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/9.0)
- MinIO server (or any S3-compatible storage)
- PostgreSQL or SQLite (for storing logs)
- Redis (optional, for Hangfire background jobs)
- Telegram bot & admin chat ID

---


# BackPilot-v2
