FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["src/Order.Api/Order.Api.csproj", "src/Order.Api/"]
COPY ["src/Order.Contracts/Order.Contracts.csproj", "src/Order.Contracts/"]

RUN dotnet restore "src/Order.Api/Order.Api.csproj"

COPY . .
WORKDIR "/src/src/Order.Api"
RUN dotnet build "Order.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Order.Api.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Order.Api.dll"]
