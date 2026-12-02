# Proyecto final de programación paralela
## Simulador de tiempos de entrega para una empresa de mensajería (C#)

### Integrantes

| Nombre | Rol |
|---|---|
| Jatna Massiel De La Cruz Mejia | Líder  Modelo y generación de datos|
| Juliana La Lima Del Carmen | Integrante  Implementación paralela |
| Joshwa Soriano Vargas | Integrante  Rendimiento, validación e informe |
| Abel Gonzalez | Integrante Implementación secuencial |

---

## Descripción

Este proyecto consiste en desarrollar un simulador académico en C# para calcular los tiempos de entrega de una empresa de mensajería bajo diferentes condiciones de tráfico. Su objetivo principal es comparar el rendimiento de una solución secuencial con una solución paralela utilizando `Parallel.For`.

El programa realiza diferentes cantidades de simulaciones y calcula estadísticas como el tiempo promedio, mínimo y máximo de entrega, además de la cantidad y el porcentaje de entregas que cumplen o superan determinados tiempos.

Las pruebas de rendimiento presentadas en este documento se realizaron ejecutando el programa desde una laptop personal. Por lo tanto, los tiempos registrados corresponden a mediciones reales obtenidas durante esas ejecuciones, aunque pueden variar dependiendo del equipo y de las condiciones en las que se ejecute el programa.

Es importante aclarar que el modelo de tráfico utilizado es académico: las condiciones y los tiempos se generan siguiendo las reglas establecidas para el proyecto. Por esta razón, los resultados no representan predicciones del tráfico ni de los tiempos de entrega de una empresa real.

## Repositorio del proyecto

El código fuente y los archivos del proyecto se encuentran disponibles en GitHub:

[Grupo No. 2 - Proyecto final de programación paralela](https://github.com/Jatna-19/Grupo-No.2-Paralela-Proyecto-final)

---

## 1. Contenido del proyecto

| Archivo | Descripción |
|---|---|
| `Program.cs` | Código fuente completo: modelo, versión secuencial, versión paralela, validación y medición. |
| `SimuladorEntregas.csproj` | Archivo de proyecto de consola (.NET 8). |
| `README.md` | Este documento: instrucciones, diseño, resultados y análisis. |

---

## 2. Requisitos

- **.NET SDK 8.0 o superior:** https://dotnet.microsoft.com/download.
- Cualquier sistema operativo compatible con .NET.
- Opcional: Visual Studio 2022 o Visual Studio Code.

Para verificar la instalación, utiliza:

```bash
dotnet --version
```

---

## 3. Cómo ejecutar el proyecto

### Desde la terminal

1. Abre una terminal en la carpeta del proyecto.
2. Ejecuta el siguiente comando:

```bash
dotnet run -c Release
```

Se recomienda utilizar el modo **Release** para realizar las mediciones de rendimiento.

Por defecto, el programa prueba las siguientes cantidades:

- 10 000 simulaciones.
- 100 000 simulaciones.
- 1 000 000 de simulaciones.

### Ejecutar con cantidades diferentes

También se pueden indicar otras cantidades desde la terminal:

```bash
dotnet run -c Release -- 5000 50000 500000
```

Se pueden pasar una o varias cantidades separadas por espacios.

### Desde Visual Studio

1. Abre el archivo `SimuladorEntregas.csproj`.
2. Selecciona la configuración **Release**.
3. Ejecuta el programa con `Ctrl + F5` (iniciar sin depurar).

Se recomienda evitar el modo Debug durante las mediciones, ya que puede alterar los tiempos obtenidos.

### Código de salida

- `0`: todas las validaciones entre la versión secuencial y paralela coinciden.
- `1`: hubo diferencias o falló la autoprueba.
- `2`: los argumentos proporcionados no son válidos.

---

## 4. Modelo de la simulación

Cada simulación representa una entrega independiente que utiliza el mismo recorrido de tres tramos:

| Tramo | Tiempo base | En segundos |
|---|---:|---:|
| Centro de distribución a avenida principal | 8 min | 480 |
| Avenida principal a zona residencial | 12 min | 720 |
| Zona residencial al destino | 5 min | 300 |

Para cada tramo se genera un número entero entre 0 y 99 que determina la condición del tráfico:

- **0 a 59:** tráfico normal. El tiempo se mantiene.
- **60 a 89:** tráfico moderado. El tiempo aumenta un 50 %.
- **90 a 99:** tráfico congestionado. El tiempo se duplica.

El tiempo total de cada entrega se obtiene sumando los tres tramos. Todos los cálculos se realizan internamente en segundos enteros.

**Ejemplo del enunciado:**

Si las condiciones son normal, moderada y congestionada, los tiempos serían:

8 + 18 + 10 = 36 minutos.

Por lo tanto, esta entrega no cuenta como una entrega de 30 minutos o menos ni como una entrega de más de 45 minutos.

El programa verifica este ejemplo al iniciar mediante una autoprueba.

---

## 5. Qué calcula el programa

El programa utiliza la clase `Acumulador` para registrar los resultados de las simulaciones.

Los datos que calcula son:

- Cantidad total de entregas.
- Suma total de segundos.
- Tiempo mínimo de entrega.
- Tiempo máximo de entrega.
- Cantidad de entregas de hasta 30 minutos, incluyendo exactamente 30 minutos.
- Cantidad de entregas de más de 45 minutos.

También calcula los siguientes valores:

- **Promedio:** suma total de segundos dividida entre la cantidad de entregas y convertida a minutos.
- **Porcentaje de entregas de hasta 30 minutos.**
- **Porcentaje de entregas de más de 45 minutos.**

Los promedios y porcentajes se presentan redondeados a dos decimales.

---

## 6. Diseño de la solución

### 6.1 Datos reproducibles

Los datos se generan antes de comenzar las mediciones mediante un generador determinista llamado SplitMix64.

El resultado depende de la semilla, el identificador de cada simulación y el número del tramo. Esto permite que:

- Ambas versiones procesen exactamente los mismos escenarios.
- Los resultados no dependan del orden de ejecución de los hilos.
- Las simulaciones produzcan los mismos resultados en diferentes ejecuciones del programa.

Los datos se almacenan en un arreglo contiguo de tipo `byte`, con tres valores por simulación.

### 6.2 Versión secuencial

La versión secuencial utiliza un único bucle que recorre todas las simulaciones una por una.

Cada resultado se agrega a un solo acumulador, donde se actualizan los totales, mínimos, máximos y conteos.

### 6.3 Versión paralela (`Parallel.For`)

La versión paralela utiliza `Parallel.For` para distribuir el procesamiento entre diferentes hilos.

Su funcionamiento se organiza de la siguiente manera:

- **Descomposición de datos:** las simulaciones se dividen en bloques contiguos.
- **Agrupamiento:** se procesan grupos de simulaciones en lugar de crear una tarea por cada entrega. El tamaño de los bloques se calcula utilizando `max(1000, n / (núcleos * 8))`.
- **Mapeo:** `Parallel.For` distribuye los bloques entre los hilos disponibles mediante el `ThreadPool`.
- **Acumuladores locales:** cada tarea utiliza su propio objeto `Acumulador`, evitando que varias tareas modifiquen los mismos datos al mismo tiempo.
- **Reducción:** al terminar el procesamiento de cada tarea, su resultado local se combina con el acumulador general mediante `lock`.

### 6.4 Variables compartidas, dependencias y condiciones de carrera

| Elemento | Tipo | Tratamiento |
|---|---|---|
| Arreglo de datos de entrada | Compartido, solo lectura | Ningún hilo modifica los datos. |
| Acumulador local | Privado de cada tarea | Cada tarea modifica únicamente su propio acumulador. |
| Acumulador total | Compartido | Se modifica dentro de una sección protegida con `lock`. |

**Dependencias:** no existen dependencias entre las simulaciones, porque cada entrega se calcula de manera independiente y no necesita el resultado de otra.

**Ausencia de condiciones de carrera:** durante el procesamiento, cada tarea trabaja con su propio acumulador. La única modificación compartida se realiza dentro de `lock`, evitando que varias tareas actualicen el resultado general al mismo tiempo.

Además, las operaciones de suma, mínimo, máximo y conteo permiten combinar los resultados locales sin que el orden de ejecución altere el resultado final.

**Costo de sincronización:** el bloqueo se utiliza para combinar los resultados de las tareas, no para cada simulación individual. Esto reduce el costo de sincronización.

**Uso de memoria:** el arreglo de entrada utiliza aproximadamente 3 MB para 1 000 000 de simulaciones, ya que se almacenan tres valores por entrega utilizando el tipo `byte`.

El almacenamiento contiguo también favorece la localidad de caché durante el recorrido de los datos.

---

## 7. Validación secuencial vs. paralelo

Para cada cantidad de simulaciones, el programa compara los resultados obtenidos por ambas versiones.

Se verifican los siguientes valores:

- Cantidad de entregas.
- Suma total de segundos.
- Tiempo mínimo y máximo.
- Cantidad de entregas de hasta 30 minutos.
- Cantidad de entregas de más de 45 minutos.
- Promedio y porcentajes.

El programa muestra el mensaje **"Coinciden"** cuando ambas versiones producen los mismos resultados.

---

## 8. Medición de rendimiento

Para medir el tiempo de ejecución se utiliza `Stopwatch`, mediante `Stopwatch.GetTimestamp` y `Stopwatch.GetElapsedTime`.

El procedimiento utilizado fue el siguiente:

1. Se generan los datos antes de comenzar las mediciones.
2. Se realiza una ejecución de calentamiento para preparar el entorno.
3. Se realizan cinco mediciones de la versión secuencial.
4. Se realizan cinco mediciones de la versión paralela.
5. Se calcula la mediana de las cinco mediciones.
6. Se calcula el speedup utilizando los tiempos medianos.

Solo se mide el procesamiento de las simulaciones. No se incluye la generación de datos ni la impresión de los resultados.

La fórmula utilizada para calcular el speedup es:

**Speedup = Tiempo secuencial / Tiempo paralelo**

Un resultado mayor que 1 significa que la versión paralela fue más rápida. Un resultado menor que 1 significa que la versión secuencial tuvo mejor rendimiento.

También se registra información del procesador, la cantidad de núcleos lógicos, el runtime y el sistema operativo utilizado.

---

## 9. Resultados de las pruebas

### Equipo utilizado

Las pruebas se realizaron desde una laptop personal con las siguientes características:

| Característica | Información |
|---|---|
| Procesador | Intel64 Family 6 Model 142 Stepping 9 (GenuineIntel) |
| Núcleos lógicos | 4 |
| Runtime | .NET 8.0.16 |
| Sistema operativo | Windows 10.0.26100 |

Se realizaron dos ejecuciones completas del programa mediante el comando `dotnet run -c Release`.

Los resultados de las simulaciones fueron iguales en ambas ejecuciones porque los datos se generan de manera reproducible. Los tiempos de procesamiento sí presentaron variaciones, debido a las condiciones del equipo durante cada prueba.

### 9.1 Resultados de la simulación

Los siguientes resultados fueron iguales en las dos ejecuciones:

| Simulaciones | Suma de segundos | Promedio (min) | Mín / Máx (min) | Hasta 30 min | Más de 45 min | Validación |
|---|---:|---:|---:|---:|---:|---|
| 10 000 | 18 733 080 | 31,22 | 25,00 / 50,00 | 4 691 (46,91 %) | 73 (0,73 %) | Coinciden |
| 100 000 | 187 553 610 | 31,26 | 25,00 / 50,00 | 46 751 (46,75 %) | 736 (0,74 %) | Coinciden |
| 1 000 000 | 1 874 793 840 | 31,25 | 25,00 / 50,00 | 468 756 (46,88 %) | 7 105 (0,71 %) | Coinciden |

### 9.2 Tiempos y speedup

Los siguientes valores corresponden a la mediana de cinco mediciones de cada versión:

| Simulaciones | Ejecución | Secuencial (ms) | Paralelo (ms) | Speedup |
|---|---:|---:|---:|---:|
| 10 000 | 1 | 0,270 | 0,551 | 0,49 |
| 10 000 | 2 | 0,264 | 0,488 | 0,54 |
| 100 000 | 1 | 3,177 | 2,685 | 1,18 |
| 100 000 | 2 | 2,791 | 2,509 | 1,11 |
| 1 000 000 | 1 | 54,230 | 24,649 | 2,20 |
| 1 000 000 | 2 | 44,300 | 13,328 | 3,32 |

### 9.3 Salida completa de la ejecución 1

```text
=== Simulador de tiempos de entrega: secuencial vs Parallel.For ===
Procesador: Intel64 Family 6 Model 142 Stepping 9, GenuineIntel
Núcleos lógicos: 4
Runtime: .NET 8.0.16 | SO: Microsoft Windows 10.0.26100

Autoprueba del ejemplo del enunciado (36 min, no <=30 ni >45): OK

--- 10 000 simulaciones ---
Simulaciones:                    10 000
Suma total de segundos:          18 733 080
Tiempo promedio de entrega:      31,22 minutos
Tiempo mínimo / máximo:          25,00 / 50,00 minutos
Entregas hasta 30 minutos:       4 691 (46,91 %)
Entregas de más de 45 minutos:   73 (0,73 %)
Validación secuencial vs paralelo: Coinciden
Mediciones secuencial (ms):      0,409 | 0,276 | 0,270 | 0,262 | 0,251
Mediciones paralelo (ms):        0,606 | 0,566 | 0,516 | 0,551 | 0,513
Mediana secuencial / paralelo:   0,270 / 0,551 ms
Speedup:                         0,49 veces

--- 100 000 simulaciones ---
Simulaciones:                    100 000
Suma total de segundos:          187 553 610
Tiempo promedio de entrega:      31,26 minutos
Tiempo mínimo / máximo:          25,00 / 50,00 minutos
Entregas hasta 30 minutos:       46 751 (46,75 %)
Entregas de más de 45 minutos:   736 (0,74 %)
Validación secuencial vs paralelo: Coinciden
Mediciones secuencial (ms):      4,437 | 3,846 | 2,860 | 3,177 | 2,692
Mediciones paralelo (ms):        11,907 | 3,379 | 2,417 | 2,685 | 2,277
Mediana secuencial / paralelo:   3,177 / 2,685 ms
Speedup:                         1,18 veces

--- 1 000 000 simulaciones ---
Simulaciones:                    1 000 000
Suma total de segundos:          1 874 793 840
Tiempo promedio de entrega:      31,25 minutos
Tiempo mínimo / máximo:          25,00 / 50,00 minutos
Entregas hasta 30 minutos:       468 756 (46,88 %)
Entregas de más de 45 minutos:   7 105 (0,71 %)
Validación secuencial vs paralelo: Coinciden
Mediciones secuencial (ms):      40,129 | 79,844 | 57,249 | 54,230 | 31,416
Mediciones paralelo (ms):        36,295 | 67,214 | 20,926 | 17,663 | 24,649
Mediana secuencial / paralelo:   54,230 / 24,649 ms
Speedup:                         2,20 veces

RESULTADO GLOBAL: todas las validaciones secuencial vs paralelo coinciden.
```

### 9.4 Salida completa de la ejecución 2

```text
=== Simulador de tiempos de entrega: secuencial vs Parallel.For ===
Procesador: Intel64 Family 6 Model 142 Stepping 9, GenuineIntel
Núcleos lógicos: 4
Runtime: .NET 8.0.16 | SO: Microsoft Windows 10.0.26100

Autoprueba del ejemplo del enunciado (36 min, no <=30 ni >45): OK

--- 10 000 simulaciones ---
Simulaciones:                    10 000
Suma total de segundos:          18 733 080
Tiempo promedio de entrega:      31,22 minutos
Tiempo mínimo / máximo:          25,00 / 50,00 minutos
Entregas hasta 30 minutos:       4 691 (46,91 %)
Entregas de más de 45 minutos:   73 (0,73 %)
Validación secuencial vs paralelo: Coinciden
Mediciones secuencial (ms):      0,264 | 1,369 | 0,360 | 0,253 | 0,253
Mediciones paralelo (ms):        0,664 | 0,488 | 0,591 | 0,402 | 0,393
Mediana secuencial / paralelo:   0,264 / 0,488 ms
Speedup:                         0,54 veces

--- 100 000 simulaciones ---
Simulaciones:                    100 000
Suma total de segundos:          187 553 610
Tiempo promedio de entrega:      31,26 minutos
Tiempo mínimo / máximo:          25,00 / 50,00 minutos
Entregas hasta 30 minutos:       46 751 (46,75 %)
Entregas de más de 45 minutos:   736 (0,74 %)
Validación secuencial vs paralelo: Coinciden
Mediciones secuencial (ms):      2,672 | 3,884 | 2,504 | 2,791 | 3,636
Mediciones paralelo (ms):        3,848 | 1,227 | 2,274 | 4,051 | 2,509
Mediana secuencial / paralelo:   2,791 / 2,509 ms
Speedup:                         1,11 veces

--- 1 000 000 simulaciones ---
Simulaciones:                    1 000 000
Suma total de segundos:          1 874 793 840
Tiempo promedio de entrega:      31,25 minutos
Tiempo mínimo / máximo:          25,00 / 50,00 minutos
Entregas hasta 30 minutos:       468 756 (46,88 %)
Entregas de más de 45 minutos:   7 105 (0,71 %)
Validación secuencial vs paralelo: Coinciden
Mediciones secuencial (ms):      94,595 | 52,642 | 44,300 | 28,421 | 28,328
Mediciones paralelo (ms):        55,576 | 35,487 | 13,328 | 7,570 | 9,791
Mediana secuencial / paralelo:   44,300 / 13,328 ms
Speedup:                         3,32 veces

RESULTADO GLOBAL: todas las validaciones secuencial vs paralelo coinciden.
```

---

## 10. Análisis de resultados

1. **Corrección de los resultados:** en las tres cantidades de simulaciones y en las dos ejecuciones, la versión secuencial y la paralela produjeron los mismos resultados. Esto demuestra que ambas procesan los mismos datos y que la reducción de los acumuladores mantiene la consistencia de los cálculos.

2. **Rango de los resultados:** el tiempo mínimo fue de 25 minutos, cuando los tres tramos tuvieron tráfico normal. El máximo fue de 50 minutos, cuando los tres tramos estuvieron congestionados. El promedio se mantuvo cerca de 31,25 minutos al aumentar la cantidad de simulaciones.

3. **10 000 simulaciones:** los speedups fueron 0,49 y 0,54. En ambos casos la versión secuencial fue más rápida. Esto sucede porque el trabajo es pequeño y el costo adicional de distribuir las tareas y combinar los resultados supera el beneficio de procesar en paralelo.

4. **100 000 simulaciones:** los speedups fueron 1,18 y 1,11. La versión paralela comenzó a mostrar una pequeña mejora, aunque la diferencia todavía fue reducida.

5. **1 000 000 de simulaciones:** los speedups fueron 2,20 y 3,32. En esta cantidad se observó una mejora más clara, porque el trabajo es mayor y la sobrecarga de la ejecución paralela se distribuye entre más simulaciones.

6. **Variación de los tiempos:** los resultados de rendimiento cambiaron entre las dos ejecuciones. Esto puede deberse a otros procesos activos, al sistema operativo, a la frecuencia del procesador y a que algunas mediciones duran pocos milisegundos. Por esa razón se realizaron cinco mediciones por versión y se utilizó la mediana para comparar los resultados.

### Relación con la ley de Amdahl

La ley de Amdahl explica que el rendimiento de un programa paralelo está limitado por la parte del trabajo que no se puede ejecutar en paralelo.

Su fórmula es:

```text
S = 1 / ((1 - p) + (p / N))
```

Donde:

- `S` representa el speedup.
- `p` representa la parte del programa que se puede paralelizar.
- `N` representa la cantidad de unidades de procesamiento consideradas en el modelo.

En este proyecto se registraron cuatro núcleos lógicos. Bajo un modelo idealizado de cuatro unidades de procesamiento equivalentes y sin sobrecarga, el límite teórico de referencia sería 4. Sin embargo, en una computadora real el resultado puede ser menor debido a la parte secuencial, la sincronización y otros factores del sistema.

El mejor resultado medido fue de **3,32 veces** con 1 000 000 de simulaciones. Este valor se acerca a la referencia teórica de 4, pero no significa que siempre se obtendrá ese rendimiento. Los cuatro núcleos registrados son lógicos y no necesariamente equivalen a cuatro núcleos físicos independientes.

La generación de datos, la distribución de tareas y la reducción final de los acumuladores también representan trabajo que influye en el tiempo total.

---

## 11. Conclusiones

- La solución paralela con `Parallel.For` permitió procesar las simulaciones utilizando varios hilos y obtener los mismos resultados que la versión secuencial.
- El uso de acumuladores locales y `lock` permitió evitar condiciones de carrera durante la combinación de los resultados.
- La programación paralela no siempre es más rápida. Con 10 000 simulaciones, la versión secuencial obtuvo mejores tiempos debido a la sobrecarga de la ejecución paralela.
- Con 1 000 000 de simulaciones se observó una mejora importante, con speedups de 2,20 y 3,32 en las dos ejecuciones realizadas.
- La generación de datos reproducibles permitió comparar ambas versiones utilizando exactamente los mismos escenarios.
- Las mediciones dependen del equipo utilizado y de las condiciones de ejecución. Por eso se realizaron dos ejecuciones completas y se utilizó la mediana de cinco mediciones para cada versión.

En general, el proyecto permitió comprobar cómo la programación paralela puede mejorar el rendimiento cuando existe una cantidad suficiente de trabajo independiente, aunque su beneficio depende del tamaño del problema y de las características del equipo.

---

## 12. Guía para la demostración individual

Para la demostración del proyecto se recomienda poder explicar los siguientes puntos:

- Cómo se aplican las reglas del tráfico mediante el método `TiempoTramo`.
- Cómo se generan los datos reproducibles mediante SplitMix64.
- Cuál es la diferencia entre la versión secuencial y la paralela.
- Cómo funciona `Parallel.For`.
- Para qué se utilizan los acumuladores locales y `lock`.
- Qué es una condición de carrera y cómo se evita en el proyecto.
- Qué significa el speedup y por qué puede ser menor que 1.
- Qué relación tiene el proyecto con la ley de Amdahl.

Para realizar una prueba durante la demostración se puede ejecutar:

```bash
dotnet run -c Release -- 100000
```

---

## 13. Solución de problemas

| Problema | Solución |
|---|---|
| `dotnet: command not found` | Instalar el SDK de .NET 8 o superior y reiniciar la terminal. |
| Error al encontrar el proyecto | Verificar que la terminal esté ubicada en la carpeta donde se encuentra `SimuladorEntregas.csproj`. |
| Error de versión de framework | Verificar que se tenga instalado un SDK compatible con .NET 8. |
| Speedup menor que 1 con 10 000 simulaciones | Es normal: el trabajo es pequeño y la sobrecarga paralela puede ser mayor que el beneficio. |
| Tiempos muy variables | Cerrar otros programas, utilizar el modo Release y realizar varias mediciones. |

---

**Repositorio:** https://github.com/Jatna-19/Grupo-No.2-Paralela-Proyecto-final