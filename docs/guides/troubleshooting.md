# Sorun giderme

| Belirti | Neden | Çözüm |
|---|---|---|
| API açılmıyor, günlükte eksik ya da `CHANGE_ME` gizli değer hatası | `.env` üretilmemiş ya da örnek dosya kopyalanmış | `node scripts/setup-secrets.mjs` |
| API açılışta şifreleme anahtarı hatasıyla duruyor | Veritabanı başka bir anahtarla yazılmış (yeni `.env`, eski birim) | Eski anahtarı geri koyun ([alan şifreleme](encryption.md)); demo verisiyse `docker compose down -v` (**tüm veriyi siler**) |
| Giriş kodu gelmiyor | Geliştirmede e-posta dışarı gitmez | Mailpit: http://localhost:8126; `docker compose ps` ile worker'ın çalıştığına bakın |
| `429 Too Many Requests` | 5 dakikada 5 hatalı giriş | `Retry-After` süresi kadar bekleyin |
| Bildirim ya da e-posta gecikiyor | RabbitMQ ya da Worker kapalı | Olaylar kaybolmaz; servis dönünce gönderilir. Yönetim → Sistem durumu ekranında bekleyen sayısına bakın |
| "Bağlantı noktası kullanımda" | 3100, 8126, 5342 ya da 15673 başka bir programda | O programı kapatın ya da `docker-compose.yml`'deki bağlantı noktasını değiştirin |
| Doğrulama uygulamasının kodu kabul edilmiyor | Telefonun ya da sunucunun saati kaymış, ya da kod az önce kullanıldı | Saati otomatik ayarlayın, sıradaki kodu deneyin. Telefon kayıpsa yedek kod kullanın; o da yoksa IT parolayı sıfırlar |
| Passkey düğmesi çalışmıyor, mesaj gönderilemiyor | Tarayıcı güvenli bağlantı istiyor | `localhost` ya da HTTPS kullanın ([telefondan deneme](phone.md)) |
| Sağlık durumu | — | http://localhost:3100/health/ready hangi bağımlılığın sorunlu olduğunu gösterir; ayrıntı Seq'te (http://localhost:5342) |
