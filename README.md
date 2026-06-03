# 🚀 TFG.EventDrivenBenchmark

Banco de pruebas en .NET 10 para comparar cuatro arquitecturas event-driven —MediatR, PostgreSQL + Outbox, Redis Pub/Sub y RabbitMQ + EasyNetQ— bajo idénticas condiciones, midiendo latencia, throughput, tráfico de red y comportamiento frente a fallos del consumidor.

---

## 🎓 Propuesta de Trabajo de Fin de Grado

### 📡 Arquitecturas Event-Driven en .NET: Análisis de Rendimiento, Fiabilidad y Tráfico de Red

En el contexto del desarrollo de aplicaciones distribuidas, la adopción de arquitecturas event-driven permite desacoplar componentes, mejorar la escalabilidad y optimizar la resiliencia de los sistemas. Este trabajo fin de grado propone un análisis comparativo de diferentes mecanismos de gestión de eventos en aplicaciones .NET, incluyendo eventos en memoria, colas basadas en bases de datos como puede ser PostgreSQL, sistemas en memoria como Redis y brokers de mensajería como RabbitMQ y Kafka.

El estudio combina un enfoque de rendimiento de aplicación con un análisis del tráfico de red, utilizando herramientas como Wireshark para capturar y analizar la comunicación entre componentes. Se medirán métricas de latencia, throughput, resiliencia a fallos, número de paquetes y overhead de protocolo, evaluando cómo cada estrategia impacta en la eficiencia del sistema y en la utilización de la red.

El objetivo es proporcionar criterios claros para elegir la estrategia de eventos más adecuada según la arquitectura existente, el volumen de mensajes y la necesidad de persistencia, ofreciendo un enfoque práctico para evolucionar monolitos hacia sistemas distribuidos de manera eficiente y escalable, con especial atención a las implicaciones en la capa de comunicaciones.

---

## 🛠️ Tecnologías comparadas

| # | Arquitectura | Tipo | Persistencia | Servicio externo |
|---|---|---|---|---|
| 1 | MediatR | In-process | No | Ninguno |
| 2 | Redis Pub/Sub | Broker en memoria | No | Redis |
| 3 | RabbitMQ + EasyNetQ | Broker AMQP | Sí (colas durables) | RabbitMQ |
| 4 | PostgreSQL + Outbox | Cola sobre base de datos | Sí (tabla `outbox_messages`) | PostgreSQL |

Todas las implementaciones publican el mismo evento (`OrderCreatedEvent`) a través de la misma interfaz (`IEventBus`), de modo que las diferencias observadas reflejan únicamente el mecanismo subyacente.

---

## 📂 Estructura de la solución

```
TFG.EventDrivenBenchmark/
├── TFG.EventDrivenBenchmark.slnx
├── docker-compose.yml                       # Servicios: rabbitmq, redis, postgres
├── init-db.sql                              # DDL inicial de la tabla outbox_messages
├── README.md                                # Este archivo
├── README_EJECUCION.md                      # Guía paso a paso para la ejecución oficial
├── results/                                 # CSVs y capturas .pcapng generados localmente
├── results_official/                        # Resultados oficiales agrupados por tecnología
│   ├── mediatr/
│   ├── redis/
│   ├── rabbitmq/
│   └── outbox/
└── src/
    ├── TFG.EventDrivenBenchmark.Core/       # Modelo de evento, IEventBus, CsvExporter, parser CLI
    ├── TFG.EventDrivenBenchmark.MediatR/    # Implementación in-process con MediatR
    ├── TFG.EventDrivenBenchmark.Redis/      # StackExchange.Redis (PUBLISH/SUBSCRIBE)
    ├── TFG.EventDrivenBenchmark.RabbitMQ/   # EasyNetQ sobre exchange fanout
    └── TFG.EventDrivenBenchmark.Outbox/     # Productor transaccional + worker de polling
```

Cada proyecto de implementación es una aplicación de consola autónoma con argumentos CLI homogéneos.

---

## ✅ Prerrequisitos

- **.NET 10 SDK** — `dotnet --version` debe devolver `10.x.x`
- **Docker Desktop** — para los servicios Redis, RabbitMQ y PostgreSQL
- **Wireshark** *(opcional, solo para el análisis de tráfico)*

---

## ⚙️ Puesta en marcha

### 1️⃣ Clonar y restaurar dependencias

```powershell
git clone https://github.com/<usuario>/TFG.EventDrivenBenchmark.git
cd TFG.EventDrivenBenchmark
dotnet restore TFG.EventDrivenBenchmark.slnx
```

### 2️⃣ Arrancar únicamente el servicio que se vaya a medir 🐳

Para reducir interferencias durante las mediciones, **no se arrancan los tres servicios a la vez**.

| Tecnología | Comando arranque | Comando parada |
|---|---|---|
| MediatR | *(no aplica, in-process)* | — |
| Redis | `docker compose up -d redis` | `docker compose stop redis` |
| RabbitMQ | `docker compose up -d rabbitmq` | `docker compose stop rabbitmq` |
| PostgreSQL + Outbox | `docker compose up -d postgres` | `docker compose stop postgres` |

### 3️⃣ Ejecutar un escenario ▶️

```powershell
dotnet run --project src/TFG.EventDrivenBenchmark.<Tecnologia> -c Release -- --scenario normal --count 1000 --run 1
```

El bloque completo de comandos para reproducir el experimento (3 iteraciones × 3 volúmenes × escenario normal + escenario de fallo) está en [`README_EJECUCION.md`](README_EJECUCION.md).

---

## ⌨️ Argumentos CLI comunes

Todos los proyectos de implementación aceptan los mismos argumentos:

| Argumento | Valores | Por defecto | Descripción |
|---|---|---|---|
| `--scenario` | `normal` \| `failure` | `normal` | Escenario a ejecutar |
| `--mode` | `producer` \| `consumer` \| `both` | `both` | Rol del proceso (relevante en `failure`) |
| `--count` | entero | `1000` | Número de eventos a publicar |
| `--run` | entero | `1` | Número de iteración (para nombrar el CSV) |
| `--output` | ruta | `results/{arquitectura}_{scenario}_{count}_run{N}.csv` | Ruta del CSV de salida |

---

## 🧪 Escenarios de prueba

### 🟢 Escenario normal — latencia, throughput y tráfico

Una sola ejecución publica `N` eventos, registra el timestamp de publicación y el de recepción de cada uno y exporta:
- Un CSV con la latencia individual evento a evento.
- Un CSV resumen con throughput, latencia media, mediana y percentil 99.

Si la tecnología usa red, se captura el tráfico con Wireshark en paralelo aplicando el filtro correspondiente al protocolo.

### 🔴 Escenario de fallo del consumidor — tasa de entrega

El productor publica `N` eventos sin que haya consumidor activo. Tras unos segundos se arranca el consumidor y se registra cuántos eventos llegan:

- **MediatR** y **Redis**: 0 % de entrega (eventos perdidos: no hay persistencia).
- **RabbitMQ**: 100 % (los mensajes esperan en la cola durable).
- **PostgreSQL + Outbox**: 100 % (las filas pendientes con `is_processed = FALSE` se procesan al arrancar el worker).

---

## 📊 Métricas medidas

| Métrica | Cálculo | Unidad |
|---|---|---|
| Latencia end-to-end | `receive_timestamp − publish_timestamp` | ms |
| Throughput | `N / tiempo_total` | eventos/s |
| Overhead de protocolo | `bytes_capturados − bytes_payload` | bytes |
| Tasa de entrega en fallo | `eventos_recibidos / eventos_publicados × 100` | % |

Se reportan media, mediana y percentil 99 de la latencia, calculados sobre tres iteraciones por escenario y volumen (100, 1 000 y 10 000 eventos).

---

## 🔍 Filtros Wireshark

Para capturar tráfico durante las ejecuciones del escenario normal:

| Tecnología | Puerto | Filtro Wireshark |
|---|---|---|
| Redis | 6379 | `tcp.port == 6379` |
| RabbitMQ | 5672 | `tcp.port == 5672` |
| PostgreSQL + Outbox | 5432 | `tcp.port == 5432` |
| MediatR | — | No aplica (in-process) |

Las capturas se guardan como `results/{tecnologia}_normal_{count}_run{N}.pcapng`.

---

## 📦 Modelo del evento

```csharp
namespace TFG.EventDrivenBenchmark.Core;

public class OrderCreatedEvent
{
    public Guid OrderId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal TotalPrice { get; set; }
    public DateTime CreatedAt { get; set; }
    public long PublishTimestampTicks { get; set; }
}
```

Y el contrato común:

```csharp
public interface IEventBus
{
    Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default)
        where T : class;
}
```

---

## 📑 Formato de los CSV de salida

**Latencia por evento** — `results/{arquitectura}_normal_{count}_run{N}.csv`

```csv
event_id,publish_timestamp_ticks,receive_timestamp_ticks,latency_ms
```

**Resumen de throughput** — `results/{arquitectura}_throughput_{count}_run{N}.csv`

```csv
architecture,total_events,total_time_ms,throughput_per_sec,mean_latency_ms,median_latency_ms,p99_latency_ms
```

**Escenario de fallo** — `results/{arquitectura}_failure_{count}_run{N}.csv`

```csv
architecture,events_published,events_received,delivery_rate_percent
```

---

## ✍️ Autoría

Trabajo de Fin de Grado — Ingeniería en Tecnologías de Telecomunicación (rama Telemática), Universidad Pública de Navarra (UPNA).

## 📄 Licencia

Distribuido bajo licencia **MIT**. Consulta el archivo [LICENSE](LICENSE) para más detalles.
