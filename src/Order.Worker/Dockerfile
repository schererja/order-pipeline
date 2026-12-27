FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["src/Order.Worker/Order.Worker.csproj", "src/Order.Worker/"]
COPY ["src/Order.Contracts/Order.Contracts.csproj", "src/Order.Contracts/"]

RUN dotnet restore "src/Order.Worker/Order.Worker.csproj"

COPY . .
WORKDIR "/src/src/Order.Worker"
RUN dotnet build "Order.Worker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Order.Worker.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Order.Worker.dll"]
