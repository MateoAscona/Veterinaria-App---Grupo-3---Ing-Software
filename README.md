# Sistema de Gestion Veterinaria

Trabajo practico universitario desarrollado como aplicacion de escritorio para la gestion basica de una veterinaria.

## Inicio rapido

1. Abrir la solucion `VeterinaryApp.sln` con Visual Studio 2022 o superior.
2. Restaurar dependencias y compilar el proyecto.
3. Ejecutar `src/VeterinaryApp.WinForms`.
4. Iniciar sesion con alguna de las credenciales de demo.

### Comandos utiles

```bash
dotnet restore
dotnet build
dotnet run --project src/VeterinaryApp.WinForms
dotnet test
```

## Credenciales de acceso

- Admin: `admin / Admin123!`
- Demo recepcion: `reception.demo / Demo123!`
- Demo veterinario: `vet.vega / Demo123!`
- Demo solo lectura: `readonly.demo / Demo123!`

## Base de datos

- La aplicacion usa SQLite local.
- La base se encuentra en la carpeta `Data`.
- Si la base esta vacia, la app crea datos demo automaticamente.
- No borrar ni mover la carpeta `Data`.

## Funciones incluidas

- Clientes y mascotas
- Turnos
- Consultas medicas
- Historial clinico por mascota
- Productos, proveedores, tipos, especies y razas
- Ventas
- Administracion basica

## Que incluye el proyecto

- Aplicacion de escritorio desarrollada con .NET 8 y Windows Forms.
- Arquitectura separada en capas: Domain, Application, Infrastructure y WinForms.
- Persistencia local con SQLite.
- Pruebas automatizadas para capas de aplicacion e infraestructura.
- Datos demo para facilitar la evaluacion funcional.

## Que no incluye

- Reportes.
- Facturacion electronica.
- Acceso web.
- Funcionamiento multiusuario distribuido en red.
- Integraciones con servicios externos.

## Estructura del repositorio

| Ruta | Descripcion |
|------|-------------|
| `src/VeterinaryApp.Domain` | Entidades y reglas del dominio. |
| `src/VeterinaryApp.Application` | Casos de uso, servicios y contratos. |
| `src/VeterinaryApp.Infrastructure` | Persistencia, repositorios y configuracion tecnica. |
| `src/VeterinaryApp.WinForms` | Interfaz de escritorio y punto de inicio de la aplicacion. |
| `tests/` | Pruebas automatizadas del sistema. |

## Observaciones

- El sistema es local y de escritorio.
- No incluye reportes, facturacion electronica ni acceso web.
- La carpeta `documentation/` no forma parte del versionado del repositorio.