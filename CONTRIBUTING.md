# Contributing to GCSAR Crop Model

Thank you for your interest in contributing to the GCSAR Crop Model project! This document provides guidelines and instructions for contributing.

## Getting Started

1. Fork the repository
2. Clone your fork locally:
   ```bash
   git clone https://github.com/YOUR_USERNAME/GCSAR.CropModel.git
   ```
3. Create a new branch for your feature or fix:
   ```bash
   git checkout -b feature/your-feature-name
   ```

## Development Setup

### Requirements
- .NET 6.0 or later
- Visual Studio 2022 or Visual Studio Code
- Git

### Building the Project
```bash
dotnet build GCSAR.CropModel.sln
```

### Running Tests
```bash
dotnet test GCSAR.CropModel.sln
```

## Code Style Guidelines

- Follow C# coding conventions
- Use meaningful variable and method names
- Add comments for complex logic
- Maintain consistent indentation (4 spaces)
- Run `dotnet format` before committing

## Making Changes

1. **Keep commits atomic** - Each commit should represent one logical change
2. **Write descriptive commit messages** - Start with a verb (Add, Fix, Update, etc.)
3. **Test your changes** - Ensure all tests pass before pushing
4. **Update documentation** - If your changes affect documentation, update it

## Pull Request Process

1. Push your changes to your fork
2. Create a Pull Request with a clear title and description
3. Reference any related issues (e.g., "Fixes #123")
4. Ensure all CI checks pass
5. Wait for review and address feedback

## Project Structure

- **GCSAR.CropModel.Core** - Core models and interfaces
- **GCSAR.CropModel.Engine** - Simulation engine and modules
- **GCSAR.CropModel.UI** - User interface (Windows Forms)
- **GCSAR.CropModel.Sandbox** - Testing and experimentation
- **GCSAR.CropModel.SensitivityAnalysis** - Sensitivity analysis tools
- **Phase1Harness** - Testing harness and validation data

## Module Documentation

- **Growth Module** - Plant growth simulation
- **Phenology Module** - Growth stage and development
- **Water Balance Module** - Soil water content and ETa
- **Nitrogen Module** - Nitrogen balance and scheduling
- **Vernalization Module** - Cold requirement fulfillment
- **Thermal Stress Module** - Heat stress impacts
- **Irrigation Scheduler** - Irrigation decision support
- **Weather Generation** - Climate scenario generation

## Reporting Issues

Please use the GitHub issue tracker to report bugs or suggest features. Include:
- Clear description of the issue
- Steps to reproduce (for bugs)
- Expected vs actual behavior
- Environment details (.NET version, OS, etc.)

## Questions?

Feel free to open an issue for questions or discussions about the project.

---

**Thank you for contributing to GCSAR!**
