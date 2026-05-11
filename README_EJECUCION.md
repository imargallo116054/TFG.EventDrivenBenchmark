# Instrucciones de ejecución — PC del trabajo

## 1. Prerrequisitos

Verificar antes de empezar:
- .NET 10 SDK instalado: `dotnet --version` (debe mostrar 10.x.x)
- Docker Desktop en ejecución
- Wireshark instalado (para capturar tráfico de red)

## 2. Filosofía de arranque Docker

**No arrancar todos los servicios a la vez.** Cada tecnología usa un único servicio.
Arrancar solo el necesario para liberar RAM y CPU durante las mediciones.

| Tecnología | Servicio Docker | Comando arranque | Comando parada |
|---|---|---|---|
| MediatR | Ninguno (in-process) | — | — |
| Redis | redis | `docker compose up -d redis` | `docker compose stop redis` |
| RabbitMQ | rabbitmq | `docker compose up -d rabbitmq` | `docker compose stop rabbitmq` |
| PostgreSQL+Outbox | postgres | `docker compose up -d postgres` | `docker compose stop postgres` |

Verificar que el contenedor está Running antes de ejecutar:
```
docker compose ps
```

## 3. Ruta de resultados

Todos los CSVs se generan en la subcarpeta `results/` dentro de la raíz de la solución.
Al terminar cada tecnología, copiar esa carpeta al PC personal en `results_official/{tecnologia}/`
y limpiarla antes de pasar a la siguiente tecnología.

---

## 4. MediatR

> MediatR es in-process. **No requiere Docker.** No genera tráfico de red: no capturar con Wireshark.

### Escenario normal (9 ejecuciones)

```
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 100 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 100 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 100 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 1000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 1000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 1000 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 10000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 10000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario normal --count 10000 --run 3
```

### Escenario fallo (3 ejecuciones — solo modo producer)

> MediatR es in-process: sin broker externo, el modo consumer no aplica.
> El modo producer demuestra que sin handler registrado los eventos se pierden (0% entrega).

```
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario failure --mode producer --count 100 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario failure --mode producer --count 100 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.MediatR -c Release -- --scenario failure --mode producer --count 100 --run 3
```

---

## 5. Redis

> Arrancar antes: `docker compose up -d redis`
> Wireshark: filtro `tcp.port == 6379` — capturar durante las ejecuciones del escenario normal.
> Redis **no tiene persistencia**: los eventos publicados sin suscriptor activo se pierden (0% entrega en fallo).

### Escenario normal (9 ejecuciones — capturar con Wireshark cada una)

```
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 100 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 100 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 100 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 1000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 1000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 1000 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 10000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 10000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario normal --count 10000 --run 3
```

### Escenario fallo (3 iteraciones — dos terminales separadas por iteración)

> Terminal 1 (producer): publica sin suscriptor → Redis descarta los mensajes.
> Terminal 2 (consumer): arranca después, espera 10 s → recibe 0 eventos.

```
# Iteración 1
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario failure --mode producer --count 100 --run 1
# Terminal 2 (tras terminar el producer):
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario failure --mode consumer --count 100 --run 1

# Iteración 2
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario failure --mode producer --count 100 --run 2
# Terminal 2:
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario failure --mode consumer --count 100 --run 2

# Iteración 3
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario failure --mode producer --count 100 --run 3
# Terminal 2:
dotnet run --project src/TFG.EventDrivenBenchmark.Redis -c Release -- --scenario failure --mode consumer --count 100 --run 3
```

> Al terminar: `docker compose stop redis`

---

## 6. RabbitMQ

> Arrancar antes: `docker compose up -d rabbitmq`
> Wireshark: filtro `tcp.port == 5672` — capturar durante las ejecuciones del escenario normal.
> RabbitMQ **persiste mensajes en la cola**: los eventos publicados sin consumidor activo se conservan y llegan cuando el consumidor arranca (100% entrega en fallo).

### Escenario normal (9 ejecuciones — capturar con Wireshark cada una)

```
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 100 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 100 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 100 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 1000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 1000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 1000 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 10000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 10000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario normal --count 10000 --run 3
```

### Escenario fallo (3 iteraciones — dos terminales separadas por iteración)

> Terminal 1 (producer): publica sin consumidor → mensajes persisten en la cola RabbitMQ.
> Terminal 2 (consumer): arranca después, recibe todos los mensajes encolados → 100% entrega.
> El CSV final es el generado por el consumer (sobreescribe el parcial del producer).

```
# Iteración 1
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario failure --mode producer --count 100 --run 1
# Terminal 2 (tras terminar el producer):
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario failure --mode consumer --count 100 --run 1

# Iteración 2
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario failure --mode producer --count 100 --run 2
# Terminal 2:
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario failure --mode consumer --count 100 --run 2

# Iteración 3
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario failure --mode producer --count 100 --run 3
# Terminal 2:
dotnet run --project src/TFG.EventDrivenBenchmark.RabbitMQ -c Release -- --scenario failure --mode consumer --count 100 --run 3
```

> Al terminar: `docker compose stop rabbitmq`

---

## 7. PostgreSQL + Outbox

> Arrancar antes: `docker compose up -d postgres`
> Wireshark: filtro `tcp.port == 5432` — capturar durante las ejecuciones del escenario normal.
> PostgreSQL **persiste las filas en la tabla outbox_messages**: los eventos publicados sin worker activo se conservan (is_processed = FALSE) y el worker los procesa al arrancar (100% entrega en fallo).
> Cada ejecución del escenario normal y del modo producer del escenario de fallo hace `TRUNCATE outbox_messages` al arrancar para partir de una tabla limpia.

### Escenario normal (9 ejecuciones — capturar con Wireshark cada una)

```
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 100 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 100 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 100 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 1000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 1000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 1000 --run 3

dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 10000 --run 1
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 10000 --run 2
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario normal --count 10000 --run 3
```

### Escenario fallo (3 iteraciones — dos terminales separadas por iteración)

> Terminal 1 (producer): hace TRUNCATE, inserta 100 filas y sale → filas quedan con is_processed = FALSE.
> Terminal 2 (consumer): arranca el worker que hace polling y procesa las filas pendientes → 100% entrega.
> El CSV final es el generado por el consumer (sobreescribe el parcial del producer).

```
# Iteración 1
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario failure --mode producer --count 100 --run 1
# Terminal 2 (tras terminar el producer):
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario failure --mode consumer --count 100 --run 1

# Iteración 2
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario failure --mode producer --count 100 --run 2
# Terminal 2:
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario failure --mode consumer --count 100 --run 2

# Iteración 3
# Terminal 1:
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario failure --mode producer --count 100 --run 3
# Terminal 2:
dotnet run --project src/TFG.EventDrivenBenchmark.Outbox -c Release -- --scenario failure --mode consumer --count 100 --run 3
```

### Inspeccionar la tabla outbox_messages durante o después de una ejecución

Abrir una sesión interactiva de `psql` dentro del contenedor:

```
docker exec -it tfg-postgres psql -U tfg -d eventdriven
```

Dentro del prompt `eventdriven=#` se pueden lanzar consultas SQL terminadas en `;` y metacomandos de `psql`:

```
\dt                                                           -- listar tablas
\d outbox_messages                                            -- estructura de la tabla
SELECT count(*) FROM outbox_messages;                         -- total de filas
SELECT count(*) FILTER (WHERE is_processed = FALSE) FROM outbox_messages;  -- filas pendientes
SELECT count(*) FILTER (WHERE is_processed = TRUE)  FROM outbox_messages;  -- filas procesadas
SELECT id, event_type, is_processed, created_at, processed_at
  FROM outbox_messages ORDER BY created_at DESC LIMIT 5;      -- últimas 5 filas
\q                                                            -- salir de psql
```

Útil sobre todo en el escenario de fallo: tras el `producer` se puede comprobar que hay 100 filas con `is_processed = FALSE`; tras el `consumer`, que todas pasan a `TRUE`.

> Al terminar: `docker compose stop postgres`

---

## 8. Instrucciones Wireshark (para Redis, RabbitMQ y PostgreSQL)

> Para MediatR no aplica (in-process, sin tráfico de red).

Filtros por tecnología:
- **Redis:** `tcp.port == 6379`
- **RabbitMQ:** `tcp.port == 5672`
- **PostgreSQL (Outbox):** `tcp.port == 5432`

Pasos para cada ejecución donde se requiere captura:
1. Abrir Wireshark, seleccionar el adaptador de red activo (o el loopback si aplica)
2. Aplicar el filtro correspondiente a la tecnología
3. Pulsar "Start capture"
4. Ejecutar el comando `dotnet run` en el terminal
5. Cuando el programa termine, pulsar "Stop capture" en Wireshark
6. Guardar el archivo como `results/{tecnologia}_normal_{count}_run{N}.pcapng`

---

## 9. Recoger los resultados

Una vez completadas todas las ejecuciones de una tecnología:
1. Verificar que la carpeta `results/` contiene todos los CSVs esperados
2. Copiar la carpeta `results/` completa al PC personal
3. En el PC personal, mover los archivos a `results_official/{tecnologia}/`
4. Limpiar la carpeta `results/` en el PC del trabajo antes de la siguiente tecnología
5. Parar el contenedor Docker de la tecnología terminada: `docker compose stop {servicio}`
