# BackofficeApi

Mini API de backoffice (categorías, productos y usuarios) hecha con **ASP.NET Core 10**, **EF Core + MySQL**, **JWT**, **Serilog** y **Docker**.

Hay dos formas de correrla:

- **Opción A – Local:** MySQL instalado en tu máquina + `dotnet run`. Ideal para programar y depurar.
- **Opción B – Docker:** API y MySQL en contenedores con `docker compose`. Así se despliega.

---

## Opción A – Correr en local

### 1. Crear la base de datos y el usuario en MySQL

Con el usuario `root`:

```sql
CREATE DATABASE backoffice_db CHARACTER SET utf8mb4;

CREATE USER 'backoffice_user'@'localhost' IDENTIFIED BY 'ElijanUnaClaveSegura';

GRANT ALL PRIVILEGES ON backoffice_db.* TO 'backoffice_user'@'localhost';
FLUSH PRIVILEGES;
```

Revisar que entras con el usuario nuevo y que no hay tablas:

```
mysql -u backoffice_user -p backoffice_db
SHOW TABLES;
```

### 2. Clonar y restaurar paquetes

```
git clone https://github.com/ingaaronluna/BackofficeApi.git
cd BackofficeApi
dotnet restore
```

Si los paquetes no se instalan bien, estos son los comandos:

```
dotnet add package Pomelo.EntityFrameworkCore.MySql --version 9.0.0
dotnet add package Microsoft.EntityFrameworkCore.Design --version 9.0.0
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer --version 10.0.0
dotnet add package Serilog.AspNetCore --version 10.0.0
dotnet build
```

### 3. Guardar los secretos con Secret Manager

Los secretos **nunca** van en `appsettings.json` (ese archivo se sube a git).

```
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=backoffice_db;User=backoffice_user;Password=SU_CLAVE"
```

Genera **dos claves distintas** de 32 bytes (256 bits) en Base64. Cada estudiante genera las suyas.

macOS y Linux:
```
openssl rand -base64 32
```

Windows (PowerShell):
```
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```

Guárdalas, junto con el primer administrador:

```
dotnet user-secrets set "Cifrado:Clave" "PEGA_AQUI_LA_PRIMERA_CLAVE"
dotnet user-secrets set "Jwt:Clave" "PEGA_AQUI_LA_SEGUNDA_CLAVE"
dotnet user-secrets set "Admin:Email" "admin@backoffice.local"
dotnet user-secrets set "Admin:Password" "UnaClaveDe8OMas"
dotnet user-secrets list
```

> La clave JWT **debe** estar en Base64 y tener 32 bytes o más. Si no, la API no arranca y te dice por qué.

### 4. Versión de MySQL

En `appsettings.json` pon la versión de MySQL que tienes instalada (`SELECT VERSION();`):

```json
"MySql": { "Version": "8.4.0" }
```

### 5. Correr la API

```
dotnet run
```

Al arrancar, la API:

1. **Aplica las migraciones pendientes** (crea las tablas). No hace falta correr `dotnet ef database update`.
2. **Crea el primer Administrador** con `Admin:Email` / `Admin:Password`, solo si la tabla `Usuarios` está vacía.

Swagger (solo en Development): http://localhost:5056/swagger

Para probar los endpoints usa [BackofficeApi.http](BackofficeApi.http) (extensión *REST Client* de VS Code).

### Migraciones con EF (cuando cambies los modelos)

```
dotnet tool install --global dotnet-ef --version 9.0.0
dotnet ef --version

dotnet ef migrations add NombreDelCambio
dotnet ef database update
```

Si `database update` falla por la conexión:
`dotnet ef database update --connection "Server=127.0.0.1;Port=3306;Database=backoffice_db;Uid=backoffice_user;Password=TUCLAVE;SslMode=none"`

Revisar la base por línea de comandos:

```sql
SHOW TABLES;
DESCRIBE Productos;
SHOW CREATE TABLE Productos;
```

Si la cadena de conexión da problemas, vuelve a guardarla:

```
dotnet user-secrets remove "ConnectionStrings:DefaultConnection"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=backoffice_db;User=backoffice_user;Password=TuClave"
```

---

## Opción B – Docker paso a paso

La meta no es solo que "funcione en Docker", sino construir una **buena imagen**: pequeña, rápida de reconstruir, sin secretos adentro, sin correr como root y que avise si está sana.

### Paso 0. Requisitos

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Windows/macOS) o Docker Engine + plugin Compose (Linux).
- Comprobar:

```
docker --version
docker compose version
```

### Paso 1. Entender los archivos

| Archivo | Para qué sirve |
|---|---|
| [Dockerfile](Dockerfile) | Receta para construir la imagen de la API. |
| [.dockerignore](.dockerignore) | Lo que **no** se copia a la imagen (`bin/`, `obj/`, `.git/`, `.env`...). |
| [docker-compose.yml](docker-compose.yml) | Levanta la API + MySQL juntos, con red, volúmenes y variables. |
| [.env.example](.env.example) | Plantilla de los secretos. Se copia a `.env`, que **no** se sube a git. |

### Paso 2. Cómo está hecho el Dockerfile (las buenas prácticas)

**a) Multi-etapa (multi-stage build).** Hay dos `FROM`:

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build      # ~900 MB: compila
...
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final   # ~230 MB: solo ejecuta
COPY --from=build /app/publish ./
```

La imagen final **no lleva el SDK ni el código fuente**, solo los `.dll` publicados. Es más pequeña y tiene menos cosas que se puedan atacar.

**b) Aprovechar la caché de capas.** Cada instrucción es una capa, y Docker reutiliza las capas que no cambiaron:

```dockerfile
COPY BackofficeApi.csproj ./
RUN dotnet restore          # solo se repite si cambia el .csproj
COPY . ./
RUN dotnet publish -c Release -o /app/publish --no-restore /p:UseAppHost=false
```

Si solo cambias un controlador, Docker **no** vuelve a descargar los paquetes NuGet. Si copiaras todo antes del `restore`, cada cambio de código obligaría a descargarlo todo otra vez.

**c) `.dockerignore`.** Evita mandar al build `bin/`, `obj/`, `.git/` o tu `.env`. El build es más rápido y **tus secretos no terminan dentro de la imagen**.

**d) Usuario no administrador.**

```dockerfile
RUN mkdir -p /app/logs && chown $APP_UID /app/logs
USER $APP_UID
```

Las imágenes oficiales de .NET traen el usuario `app` (`$APP_UID`). Si alguien explota la API, no tiene permisos de root dentro del contenedor.

**e) Puerto explícito.** La API escucha en `8080` (HTTP). El HTTPS lo pone un proxy (Nginx, la nube) delante del contenedor.

```dockerfile
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
```

**f) HEALTHCHECK.** Docker consulta `/health` cada 15 s y marca el contenedor como `healthy` o `unhealthy`. La imagen no trae `curl`, así que se usa `bash` con `/dev/tcp`, sin instalar nada extra:

```dockerfile
HEALTHCHECK --interval=15s --timeout=5s --start-period=30s --retries=3 \
  CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080 && printf "GET /health HTTP/1.0\r\nHost: localhost\r\n\r\n" >&3 && grep -q Healthy <&3'
```

**g) Los secretos NO van en la imagen.** Ni `ENV Jwt__Clave=...` ni `COPY .env`. Se pasan **al ejecutar** el contenedor, como variables de entorno.

### Paso 3. Crear el archivo `.env` con tus secretos

```
cp .env.example .env
```

En Windows PowerShell: `Copy-Item .env.example .env`

Genera cada valor y pégalo en `.env`:

```
openssl rand -hex 16      # MYSQL_ROOT_PASSWORD
openssl rand -hex 16      # MYSQL_PASSWORD
openssl rand -base64 32   # JWT_CLAVE
openssl rand -base64 32   # CIFRADO_CLAVE
```

Y define el primer administrador (`ADMIN_EMAIL`, `ADMIN_PASSWORD` de 8 caracteres o más).

> **Ojo:** si guardas datos cifrados con una `CIFRADO_CLAVE` y luego la cambias, esos datos ya no se pueden descifrar. Guárdala bien.

### Paso 4. Construir la imagen

```
docker build -t backoffice-api:1.0 .
```

- `-t nombre:etiqueta` le pone nombre y versión. Usa versiones (`1.0`, `1.1`...) y no solo `latest`.
- El `.` es el *contexto*: la carpeta que se manda al build (filtrada por `.dockerignore`).

Revisa la imagen y su tamaño (debe rondar los 240 MB):

```
docker image ls backoffice-api
docker history backoffice-api:1.0      # capas y cuánto pesa cada una
```

Prueba la caché: cambia un comentario en un controlador y vuelve a construir. Verás `CACHED` en el paso del `dotnet restore`.

### Paso 5. Levantar todo con Docker Compose

```
docker compose up -d --build
```

Qué pasa en orden:

1. Arranca `db` (MySQL 8.4), que crea `backoffice_db` y `backoffice_user` con las claves del `.env`.
2. Compose **espera** a que el healthcheck de MySQL diga `healthy` (`depends_on: condition: service_healthy`).
3. Arranca `api`: aplica migraciones, crea el admin y empieza a escuchar en el puerto 8080.

Revisar el estado (espera a que `api` diga `healthy`):

```
docker compose ps
```

### Paso 6. Probar

```
curl http://localhost:8080/health
```

Login con el admin del `.env`:

```
curl -X POST http://localhost:8080/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@backoffice.local","password":"TU_ADMIN_PASSWORD"}'
```

O usa [BackofficeApi.http](BackofficeApi.http) cambiando `@host` a `http://localhost:8080`.

> En Docker la API corre en `Production`: **no hay Swagger**, y `/diagnostico/ip` no existe.

### Paso 7. Logs y depuración

```
docker compose logs -f api            # logs en vivo de la API
docker compose logs db                # logs de MySQL
docker compose exec api ls /app/logs  # archivos de log de Serilog (volumen api_logs)
docker compose exec db mysql -u backoffice_user -p backoffice_db   # entrar a MySQL
docker inspect --format '{{json .State.Health}}' $(docker compose ps -q api)  # detalle del healthcheck
```

Desde tu máquina, MySQL del contenedor está en el puerto **3307** (para no chocar con tu MySQL local en el 3306).

### Paso 8. Detener y limpiar

```
docker compose down       # detiene y borra contenedores (los datos quedan en los volúmenes)
docker compose down -v    # además borra los volúmenes: base de datos y logs desde cero
```

> Las variables `MYSQL_*` solo se usan **la primera vez** que se crea el volumen. Si cambias la clave de MySQL o el nombre de la base en el `.env`, tienes que hacer `docker compose down -v` (pierdes los datos) para que se apliquen.

### Paso 9. (Opcional) Publicar la imagen en un registro

```
docker login
docker tag backoffice-api:1.0 TU_USUARIO/backoffice-api:1.0
docker push TU_USUARIO/backoffice-api:1.0
```

En el servidor solo haces `docker pull` y pasas los secretos como variables de entorno. La imagen sirve igual para cualquier ambiente.

### Paso 10. Detrás de un proxy (Nginx o la nube)

Por seguridad, la API **ignora** `X-Forwarded-For` por defecto. Si no, cualquiera podría inventarse una IP y saltarse el límite de 5 logins por minuto. Si pones un proxy delante, indica su red:

```yaml
environment:
  ProxyConfiable__Redes__0: "10.0.0.0/8"
```

### Problemas comunes

| Síntoma | Causa / solución |
|---|---|
| `Bind for 0.0.0.0:3307 failed: port is already allocated` | Ya hay otro contenedor o MySQL en ese puerto. `docker ps` y detenlo, o cambia el puerto en `docker-compose.yml`. |
| `Access denied for user 'backoffice_user'` | El volumen se creó con otra clave. `docker compose down -v` y vuelve a levantar. |
| `Jwt:Clave debe estar en Base64` | La clave no se generó con `openssl rand -base64 32`. |
| `La clave debe tener 32 bytes` (cifrado) | Igual: genera `CIFRADO_CLAVE` con `openssl rand -base64 32`. |
| `No hay usuarios y faltan Admin:Email / Admin:Password` | Falta `ADMIN_EMAIL` o `ADMIN_PASSWORD` en el `.env`. |
| La API queda `unhealthy` | `docker compose logs api` para ver el error de arranque. |

---

## Endpoints

| Método | Ruta | Quién |
|---|---|---|
| GET | `/health` | Cualquiera |
| POST | `/api/auth/login` | Cualquiera (máx. 5 por minuto por IP) |
| GET | `/api/auth/yo` | Con token |
| GET | `/api/categorias?pagina=1&tamano=10` | Con token |
| GET | `/api/categorias/{id}` | Con token |
| POST / PUT / DELETE | `/api/categorias[/{id}]` | Administrador |
| GET | `/api/productos?categoriaId=1&pagina=1&tamano=10` | Con token |
| GET | `/api/productos/{id}` | Con token |
| POST / PUT / DELETE | `/api/productos[/{id}]` | Administrador |
| GET | `/api/usuarios` | Administrador |
| GET | `/api/usuarios/{id}` | El propio usuario o Administrador |
| POST | `/api/usuarios` | Administrador (`rol`: `Administrador` o `Editor`, por defecto `Editor`) |

Los listados devuelven `{ elementos, pagina, tamano, total, totalPaginas }`. Los errores devuelven *ProblemDetails* con un `correlationId`, que también viaja en la cabecera `X-Correlation-Id` y en cada línea del log.
